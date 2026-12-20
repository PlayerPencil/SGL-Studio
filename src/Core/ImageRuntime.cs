namespace SglStudio;

// Emitted only for projects opting into the Studio-specific Image encodings.
// Standard Image/Gif/Sprite/background resources keep their original ABI and decoder.
internal static class ImageRuntime
{
    internal const string Refresh="""
/** @brief Force redraw after modifying the current pixel stream in place.
 * @details Reset native QOI/RLE offsets and the optional Studio row cache even
 * when the descriptor and its data address have not changed.
 * @param obj An initialized SGL Image object, or NULL.
 * @return Nothing.
 * @note Call on the UI thread after finishing the write, once per affected Image.
 * The format, dimensions and allocated byte count must remain unchanged. */
static inline void sgls_image_refresh(sgl_obj_t *obj)
{
    if(!obj || !((sgl_img_t *)obj)->pixmap)return;
    /*INVALIDATE*/
    sgl_img_set_pixmap(obj,((sgl_img_t *)obj)->pixmap);
}
""";

    internal const string Header="""
#ifdef __cplusplus
extern "C" {
#endif
/** @brief Bind a Studio or standard pixmap. Use this for application-side frame changes.
 * @param obj Image created by sgl_img_create.
 * @param pix New immutable descriptor.
 * @return Nothing.
 * @note UI thread only. */
void sgls_image_bind(sgl_obj_t *obj,const sgl_pixmap_t *pix);
/** @brief Discard cached pixels after replacing mapped data. Mark affected widgets dirty afterwards.
 * @return Nothing.
 * @note UI thread only. */
void sgls_image_invalidate(void);
#ifdef __cplusplus
}
#endif
""";

    internal const string Source="""
#if CONFIG_SGL_FBDEV_PIXEL_DEPTH != 16
#error Studio indexed images require RGB565
#endif
#ifndef SGLS_IMAGE_CACHE_PIXELS
#define SGLS_IMAGE_CACHE_PIXELS 0
#endif
#ifndef SGLS_IMAGE_ERROR
#define SGLS_IMAGE_ERROR(pix,y) ((void)0)
#endif
#ifndef SGLS_IMAGE_DECODE
#define SGLS_IMAGE_DECODE(pix,y) ((void)0)
#endif
enum { SGLS_A4, SGLS_ROW_RLE, SGLS_ROW_QOI, SGLS_DELTA_QOI };
typedef struct sgls_row_image {
    const sgl_pixmap_t *pix;
    const struct sgls_row_image *base;
    uint32_t size;
    uint16_t tint;
    uint8_t codec;
} sgls_row_image;
static const sgls_row_image sgls_rows[]={
/*ROWS*/
};
static void (*sgls_original_image)(sgl_surf_t *,sgl_obj_t *,sgl_event_t *);
#if SGLS_IMAGE_CACHE_PIXELS > 0
static sgl_color_t sgls_line[SGLS_IMAGE_CACHE_PIXELS];
static const sgls_row_image *sgls_last;
static unsigned sgls_last_y;
#endif

/** @brief Invalidate the shared cache before an external asset reload.
 * @return Nothing.
 * @note Single UI thread, no outstanding draw. */
void sgls_image_invalidate(void)
{
#if SGLS_IMAGE_CACHE_PIXELS > 0
    sgls_last=NULL;
#endif
}

/** @brief Read an unaligned little-endian row offset after table size validation.
 * @param p Pointer to four readable bytes.
 * @return Offset from the asset start. */
static uint32_t sgls_offset(const uint8_t *p)
{
    return p[0]|((uint32_t)p[1]<<8)|((uint32_t)p[2]<<16)|((uint32_t)p[3]<<24);
}

/** @brief Blend one covered pixel. Endpoints avoid rounding by the SGL mixer.
 * @param dst Writable pixel.
 * @param color RGB565 foreground.
 * @param alpha Coverage, 0 to 255.
 * @return Nothing. */
static inline void sgls_cover(sgl_color_t *dst,sgl_color_t color,unsigned alpha)
{
    if(alpha==255)*dst=color;
    else if(alpha)*dst=sgl_color_mixer(color,*dst,alpha);
}

/** @brief Seek directly to an indexed row and validate all runs while decoding.
 * @details An empty delta row references the corresponding key row once, never a prior delta.
 * @param im Immutable metadata.
 * @param y Source row.
 * @param x First column.
 * @param n Count of visible pixels.
 * @param dst Writable slice of n pixels.
 * @param alpha Global opacity, 0 to 255.
 * @return False on invalid arguments, offsets, runs, opcodes or component ranges. */
static bool sgls_unpack(const sgls_row_image *im,unsigned y,unsigned x,unsigned n,sgl_color_t *dst,uint8_t alpha)
{
    unsigned w=im->pix->width,h=im->pix->height;
    const uint8_t *data=im->pix->bitmap.array;
    if(!data||!dst||y>=h||x>=w||n>w-x)return false;
    if(im->codec==SGLS_A4){
        if(im->size!=(w*h+1)/2)return false;
        sgl_color_t c=sgl_rgb565_to_color(im->tint);
        for(unsigned i=0;i<n;i++){
            unsigned p=y*w+x+i;
            unsigned a=(data[p/2]>>((p&1)*4))&15;
            sgls_cover(dst+i,c,(a*alpha+7)/15);
        }
        return true;
    }
    unsigned table=(h+1)*4,begin,end;
    for(;;){
        if(im->size<table||!data)return false;
        begin=sgls_offset(data+y*4);
        end=sgls_offset(data+y*4+4);
        if(begin<table||end<begin||end>im->size)return false;
        if(begin!=end)break;
        if(!im->base||im->base->base)return false;
        im=im->base;
        data=im->pix->bitmap.array;
    }
    SGLS_IMAGE_DECODE(im->pix,y);
    unsigned col=0,pixel=0;
    while(begin<end){
        unsigned op=data[begin++],count=1;
        if(im->codec==SGLS_ROW_RLE){
            if(!op||end-begin<2)return false;
            count=op;
            pixel=data[begin]|(data[begin+1]<<8);
            begin+=2;
        }else if(op==254){
            if(end-begin<2)return false;
            pixel=(data[begin]<<8)|data[begin+1];
            begin+=2;
        }else if(op>=192){
            if(op==255)return false;
            count=(op&63)+1;
        }else{
            int r=pixel>>11,g=(pixel>>5)&63,b=pixel&31;
            if(op>=128){
                if(begin==end)return false;
                int d=(int)(op&63)-32,t=data[begin++];
                r+=d+(t>>4)-8; g+=d; b+=d+(t&15)-8;
            }else if(op>=64){
                r+=(int)((op>>4)&3)-2; g+=(int)((op>>2)&3)-2; b+=(int)(op&3)-2;
            }else return false;
            if((unsigned)r>31||(unsigned)g>63||(unsigned)b>31)return false;
            pixel=(r<<11)|(g<<5)|b;
        }
        if(count>w-col)return false;
        unsigned stop=col+count;
        sgl_color_t c=sgl_rgb565_to_color(pixel);
        for(unsigned i=col<x?x:col;i<stop&&i<x+n;i++)sgls_cover(dst+(i-x),c,alpha);
        col=stop;
    }
    return col==w;
}

/** @brief Draw one clipped row, optionally reusing the last decoded opaque row.
 * @param im Studio metadata.
 * @param y Local row.
 * @param x First visible column.
 * @param n Visible width.
 * @param dst Display slice.
 * @param alpha Global object opacity.
 * @return False if decoding failed.
 * @note Cache key includes the descriptor. A4 always blends against current pixels. */
static bool sgls_read_row(const sgls_row_image *im,unsigned y,unsigned x,unsigned n,sgl_color_t *dst,uint8_t alpha)
{
#if SGLS_IMAGE_CACHE_PIXELS > 0
    unsigned w=im->pix->width;
    if(im->codec!=SGLS_A4 && w<=SGLS_IMAGE_CACHE_PIXELS){
        if(!dst||x>=w||n>w-x)return false;
        if(sgls_last!=im||sgls_last_y!=y){
            sgls_last=NULL;
            if(!sgls_unpack(im,y,0,w,sgls_line,255))return false;
            sgls_last=im;
            sgls_last_y=y;
        }
        for(unsigned i=0;i<n;i++)sgls_cover(dst+i,sgls_line[x+i],alpha);
        return true;
    }
#endif
    return sgls_unpack(im,y,x,n,dst,alpha);
}

/** @brief Locate a descriptor without changing SGL's public structure layout.
 * @param pix Requested pixmap.
 * @return Matching metadata, or NULL for native formats. */
static const sgls_row_image *sgls_lookup(const sgl_pixmap_t *pix)
{
    for(unsigned i=0;i<sizeof(sgls_rows)/sizeof(sgls_rows[0]);i++)
        if(sgls_rows[i].pix==pix)return &sgls_rows[i];
    return NULL;
}

/** @brief Clip a Studio image against the current partial surface.
 * @param surf SGL drawing surface, nullable for non-draw events.
 * @param obj Image object.
 * @param evt SGL event.
 * @return Nothing.
 * @note Delegates destruction and all non-draw events to SGL. */
static void sgls_image_draw(sgl_surf_t *surf,sgl_obj_t *obj,sgl_event_t *evt)
{
    sgl_img_t *img=(sgl_img_t *)obj;
    const sgls_row_image *im=sgls_lookup(img->pixmap);
    if(evt->type!=SGL_EVENT_DRAW_MAIN||!im){
        sgls_original_image(surf,obj,evt);
        return;
    }
    sgl_area_t clip,bounds;
    bounds.x1=obj->coords.x1;
    bounds.y1=obj->coords.y1;
    bounds.x2=bounds.x1+im->pix->width-1;
    bounds.y2=bounds.y1+im->pix->height-1;
    if(!sgl_surf_clip(surf,&obj->area,&clip)||!sgl_area_selfclip(&clip,&bounds))return;
    for(int y=clip.y1;y<=clip.y2;y++){
        sgl_color_t *dst=sgl_surf_get_buf(surf,clip.x1-surf->x1,y-surf->y1);
        if(!sgls_read_row(im,y-bounds.y1,clip.x1-bounds.x1,clip.x2-clip.x1+1,dst,img->alpha)){
            for(int i=0;i<=clip.x2-clip.x1;i++)dst[i]=SGL_COLOR_BLACK;
            SGLS_IMAGE_ERROR(im->pix,y-bounds.y1);
        }
    }
}

/** @brief Select the decoder on Image assignment, keeping native cleanup intact.
 * @param obj Image initialized by SGL.
 * @param pix Immutable pixmap.
 * @return Nothing.
 * @note UI thread only. Repeated assignment is a no-op for immutable Studio images. */
void sgls_image_bind(sgl_obj_t *obj,const sgl_pixmap_t *pix)
{
    if(obj->construct_fn==sgls_image_draw&&((sgl_img_t *)obj)->pixmap==pix)return;
    if(obj->construct_fn==sgls_image_draw)obj->construct_fn=sgls_original_image;
    sgl_img_set_pixmap(obj,pix);
    if(sgls_lookup(pix)){
        if(!sgls_original_image)sgls_original_image=obj->construct_fn;
        obj->construct_fn=sgls_image_draw;
    }
}
""";
}
