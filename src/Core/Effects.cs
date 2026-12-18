using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        static bool Decorated(XElement w)=>!ModernInput(w) && Kind(w) is "Button" or "Rect" && (w.Attribute("gradientColor")!=null||Number(w,"shadowSize")>0);
        void EmitEffects()
        {
            var items=widgets.Where(Decorated).ToArray();
            if(items.Length==0&&!widgets.Any(w=>ModernInput(w)&&Kind(w)=="Button"&&w.Attribute("pixmap")==null))return;
            Begin(Doc("绘制增强控件背景","在当前脏区内分带混色，阴影计入控件高度，不分配渐变位图。","无",
                "[in,out] s 当前绘制表面","[in] o 当前控件","[in] top 顶色","[in] bottom 底色","[in] alpha 不透明度",
                "[in] shadow 阴影色","[in] offset 阴影高度","[in] border 边框色","[in] edge 边框不透明度","[out] face 可放置文字的区域"),
                "static void ui_face(sgl_surf_t *s, sgl_obj_t *o, sgl_color_t top, sgl_color_t bottom, uint8_t alpha, sgl_color_t shadow, int offset, sgl_color_t border, uint8_t edge, sgl_area_t *face)",false);
            Init("*face=o->coords;");
            Init("int h=face->y2-face->y1+1;");
            Init("if (offset>h/3) offset=h/3;");
            Init("h-=offset; face->y2-=offset;");
            Init("int radius=o->radius<h/2?o->radius:h/2;");
            Init("if (offset && alpha) {");
            Init("    sgl_area_t base=o->coords; base.y1+=offset;");
            Init("    sgl_draw_fill_rect(s,&o->area,&base,radius,shadow,(uint8_t)(alpha/2));");
            Init("}");
            Init("int step=(h+31)/32;");
            Init("if (step<1) return;");
            Init("for (int y=face->y1; alpha && y<=face->y2 && y<=o->area.y2; y+=step) {");
            Init("    if (y+step<=o->area.y1) continue;");
            Init("    sgl_area_t clip=o->area;");
            Init("    if (clip.y1<y) clip.y1=y;");
            Init("    if (clip.y2>=y+step) clip.y2=y+step-1;");
            Init("    if (clip.y2>face->y2) clip.y2=face->y2;");
            Init("    if (clip.y1>clip.y2) continue;");
            Init("    uint8_t mix=(uint8_t)((y-face->y1)*255/(h>1?h-1:1));");
            Init("    sgl_draw_fill_rect(s,&clip,face,radius,sgl_color_mixer(bottom,top,mix),alpha);");
            Init("}");
            Init("if (o->border && edge) sgl_draw_fill_rect_border(s,&o->area,face,radius,border,o->border,edge);");
            End();
            foreach(var kind in items.Select(Kind).Distinct()){
                var api=kind.ToLowerInvariant();
                C($"static void (*ui_original_{api})(sgl_surf_t *,sgl_obj_t *,sgl_event_t *);");
            }
            foreach(var w in items){
                var api=Kind(w).ToLowerInvariant();
                Begin(Doc($"绘制 {Id(w)}","仅接管主绘制阶段，其他输入和生命周期事件交给官方控件。","无",
                    "[in,out] s 当前表面，非绘制事件可为空","[in,out] o 当前控件","[in] e 原生事件"),
                    $"static void paint_{names[w]}(sgl_surf_t *s,sgl_obj_t *o,sgl_event_t *e)",false);
                Init($"if (e->type!=SGL_EVENT_DRAW_MAIN) {{ ui_original_{api}(s,o,e); return; }}");
                Init($"sgl_{api}_t *item=(sgl_{api}_t *)o;");
                Init("sgl_area_t face;");
                string bottom=w.Attribute("gradientColor")==null?"item->color":Rgb(w,"gradientColor","#000000");
                Init($"ui_face(s,o,item->color,{bottom},item->alpha,{Rgb(w,"shadowColor","#000000")},{Number(w,"shadowSize")},item->border_color,item->{(api=="rect"?"border_alpha":"alpha")},&face);");
                if(api=="button"){
                    Init("if (item->text && item->font) {");
                    Init("    sgl_pos_t p=sgl_get_text_pos(&face,item->font,item->text,0,(sgl_align_type_t)item->align);");
                    Init("    sgl_draw_string(s,&o->area,p.x,p.y,item->text,item->text_color,item->alpha,item->font);");
                    Init("}");
                }
                End();
            }
        }
    }
}
