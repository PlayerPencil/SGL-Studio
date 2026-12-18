using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        static bool ModernInput(XElement w)=>Kind(w) is "Button" or "Switch" or "Slider" && A(w,"variant")=="modern";

        // One original constructor per SGL class. Equal button effects share a single draw callback.
        readonly Dictionary<XElement,string> inputPainters=new();
        void EmitModernInputs()
        {
            foreach(var group in widgets.Where(ModernInput).GroupBy(Kind)){
                var api=group.Key.ToLowerInvariant();
                C($"static void (*ui_modern_original_{api})(sgl_surf_t *,sgl_obj_t *,sgl_event_t *);");
                var painters=new Dictionary<string,string>();
                foreach(var w in group){
                    string body=api switch{"button"=>ModernButton(w),"slider"=>ModernSlider,_=>ModernSwitch};
                    if(!painters.TryGetValue(body,out var fn)){
                        fn=$"ui_modern_{api}_{painters.Count}";
                        painters[body]=fn;
                        Begin(Doc($"绘制现代风格 {group.Key}","仅绘制当前脏区，输入、动画和生命周期仍交由原生控件处理。","无",
                            "[in,out] s 当前表面，非绘制事件时可为空","[in,out] o 当前控件","[in] e 原生事件"),
                            $"static void {fn}(sgl_surf_t *s, sgl_obj_t *o, sgl_event_t *e)",false);
                        Init($"if (e->type != SGL_EVENT_DRAW_MAIN) {{ ui_modern_original_{api}(s,o,e); return; }}");
                        Init($"sgl_{api}_t *item=(sgl_{api}_t *)o;");
                        foreach(var line in body.ReplaceLineEndings("\n").Split('\n'))Init(line);
                        End();
                    }
                    inputPainters[w]=fn;
                }
            }
        }

        void AttachModernInput(XElement w)
        {
            if(!inputPainters.TryGetValue(w,out var fn))return;
            var n=names[w];
            var api=Kind(w).ToLowerInvariant();
            if(w.Attribute("radius")==null){
                long radius=api switch{
                    "button"=>Math.Min(12,Math.Min(Number(w,"width")/2,Number(w,"height")/4)),
                    "slider"=>Math.Min(127,Math.Min(Number(w,"width"),Number(w,"height"))/2),
                    _=>0
                };
                if(api!="switch")Init($"sgl_{api}_set_radius({n}, {radius});");
            }
            Init($"ui_modern_original_{api}={n}->construct_fn;");
            Init($"{n}->construct_fn={fn};");
        }

        static string ModernButton(XElement w)
        {
            string rim="""
                if ((o->focus || !o->border) && face.x2-face.x1>=5 && face.y2-face.y1>=5) {
                    int r=sgl_min(o->radius,(face.y2-face.y1+1)/2);
                    sgl_draw_fill_rect_border(s,&o->area,&face,r,sgl_rgb(255,255,255),o->focus?2:1,
                                              (uint8_t)(item->alpha*(o->focus?215:56)/255));
                }
                """;
            if(w.Attribute("pixmap")!=null)return """
                sgl_area_t face=o->coords;
                ui_modern_original_button(s,o,e);
                """+"\n"+rim;
            string bottom=w.Attribute("gradientColor")==null?"sgl_color_mixer(sgl_rgb(0,0,0),item->color,36)":Rgb(w,"gradientColor","#000000");
            return $$"""
                sgl_area_t face;
                ui_face(s,o,item->color,{{bottom}},item->alpha,{{Rgb(w,"shadowColor","#000000")}},{{Number(w,"shadowSize",2)}},
                        item->border_color,item->alpha,&face);
                {{rim}}
                if (item->text && item->font) {
                    sgl_pos_t p=sgl_get_text_pos(&face,item->font,item->text,0,(sgl_align_type_t)item->align);
                    sgl_color_t text=sgl_obj_is_clickable(o)?item->text_color:
                        sgl_color_mixer(item->text_color,item->color,SGL_ALPHA_UNCLICKABLE);
                    sgl_draw_string(s,&o->area,p.x,p.y,item->text,text,item->alpha,item->font);
                }
                """;
        }

        const string ModernSwitch="""
            sgl_area_t track=o->coords;
            int width=track.x2-track.x1+1, height=track.y2-track.y1+1;
            int span=sgl_min(width,height);
            if (span<1 || !item->alpha) return;
            int radius=sgl_min(o->radius,span/2);
            uint8_t t=item->anim_value;
            sgl_draw_rect_t desc={
                .alpha=item->alpha, .border_alpha=item->alpha, .border=o->border,
                .color=sgl_color_mixer(item->color,item->bg_color,t), .border_color=item->border_color,
                .pixmap=item->pixmap, .radius=radius
            };
            sgl_draw_rect(s,&o->area,&track,&desc);
            if (span>=6 && (o->focus || !o->border))
                sgl_draw_fill_rect_border(s,&o->area,&track,radius,sgl_rgb(255,255,255),o->focus?2:1,
                                          (uint8_t)(item->alpha*(o->focus?215:46)/255));
            int gap=sgl_clamp((int)item->knob_margin+o->border,0,(span-1)/2);
            int d=span-2*gap;
            sgl_area_t knob=track;
            knob.x1+=gap+(width-span)*t/255;
            knob.x2=knob.x1+d-1;
            knob.y1+=(height-d)/2;
            knob.y2=knob.y1+d-1;
            if (knob.y2<track.y2) {
                sgl_area_t shade=knob;
                ++shade.y1; ++shade.y2;
                sgl_draw_fill_rect(s,&o->area,&shade,d/2,sgl_rgb(0,0,0),item->alpha/3);
            }
            sgl_draw_fill_rect(s,&o->area,&knob,d/2,item->knob_color,item->alpha);
            if (t && d>=8)
                sgl_draw_fill_circle(s,&o->area,sgl_mid(knob.x1,knob.x2),sgl_mid(knob.y1,knob.y2),d/5,
                                     item->color,(uint8_t)(t*item->alpha/255));
            """;

        const string ModernSlider="""
            sgl_area_t bar=o->coords, clip=o->area;
            int width=bar.x2-bar.x1+1, height=bar.y2-bar.y1+1;
            int horizontal=item->direct==SGL_DIRECT_HORIZONTAL;
            int span=sgl_min(width,height);
            if (span<1) return;
            int r=sgl_max(0,span/2-2);
            int thick=item->thickness?item->thickness:sgl_max(4,span/5);
            thick=sgl_min(thick,span);
            int x,y;
            if (horizontal) {
                bar.x1+=r+1; bar.x2-=r+1;
                bar.y1+=(height-thick)/2; bar.y2=bar.y1+thick-1;
                x=sgl_clamp(o->coords.x1+width*item->value/100-o->border,bar.x1,bar.x2);
                y=sgl_mid(bar.y1,bar.y2);
                clip.x2=sgl_min(clip.x2,x);
            } else {
                bar.y1+=r+1; bar.y2-=r+1;
                bar.x1+=(width-thick)/2; bar.x2=bar.x1+thick-1;
                x=sgl_mid(bar.x1,bar.x2);
                y=sgl_clamp(o->coords.y2-height*item->value/100+o->border,bar.y1,bar.y2);
                clip.y1=sgl_max(clip.y1,y);
            }
            if (bar.x2<bar.x1 || bar.y2<bar.y1) return;
            int radius=sgl_min(o->radius,sgl_min(thick,sgl_min(bar.x2-bar.x1+1,bar.y2-bar.y1+1))/2);
            sgl_draw_fill_rect(s,&o->area,&bar,radius,item->track_color,SGL_ALPHA_MAX);
            if (clip.x1<=clip.x2 && clip.y1<=clip.y2)
                sgl_draw_fill_rect(s,&clip,&bar,radius,item->fill_color,SGL_ALPHA_MAX);
            if (r<1) return;
            sgl_draw_fill_circle(s,&o->area,x,y,r,item->fill_color,SGL_ALPHA_MAX);
            int inner=sgl_max(1,r-(o->focus?4:2));
            sgl_draw_fill_circle(s,&o->area,x,y,inner,item->knob_color,SGL_ALPHA_MAX);
            """;
    }
}
