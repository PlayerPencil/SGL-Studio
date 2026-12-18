using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        bool FastInteger(XElement w)=>Kind(w)=="Label"&&Bind(w)!=""&&A(w,"format","%d") is "%d" or "%u"
            && Number(w,"decimals")==0 && vars.Any(v=>Var(v)==Bind(w)&&A(v,"type") is "uint8" or "uint16");

        void EmitFastInteger()
        {
            if(!widgets.Any(FastInteger))return;
            Begin(Doc("刷新无符号整数标签","从静态缓冲区的末尾逆序写入，省去通用格式解析和临时字符串。","无",
                "[in,out] obj 绑定标签","[in] value 已按变量范围限幅的数值","[out] end 标签专用数组末尾的终止符位置"),
                "static void ui_label_uint(sgl_obj_t *obj, uint16_t value, char *end)",false);
            Init("*end=0;");
            Init("do { *--end=(char)('0'+value%10u); value/=10u; } while (value);");
            Init("sgl_label_set_text(obj,end);");
            End();
        }

        // The longest sign + magnitude is at one of the two endpoints. Expressions
        // use the full saturating int32 range. String labels borrow their model.
        int TextCapacity(XElement w)
        {
            long lo=int.MinValue,hi=int.MaxValue;
            if(Bind(w)!=""){
                var variable=vars.Single(v=>Var(v)==Bind(w));
                switch(A(variable,"type")){
                    case "string":return 0;
                    case "bool":lo=0;hi=1;break;
                    case "uint8":lo=0;hi=255;break;
                    case "uint16":lo=0;hi=65535;break;
                }
                lo=Number(variable,"min",lo);
                hi=Number(variable,"max",hi);
            }
            int decimals=(int)Number(w,"decimals");
            int Length(long v){
                int digits=Math.Abs(v).ToString(CultureInfo.InvariantCulture).Length;
                return (v<0?1:0)+(decimals==0?digits:Math.Max(digits,decimals+1)+1);
            }
            string literal=Regex.Replace(A(w,"format","%d"),"%[%du]",m=>m.Value=="%%"?"%":"");
            return Encoding.UTF8.GetByteCount(literal)+Math.Max(Length(lo),Length(hi))+1;
        }

        // SGL's general linechart API requires int32_t*. Never cast narrow arrays
        // to that type. Simple plots use a canvas, advanced plots keep the SGL ABI.
        static bool SimplePlot(XElement w)=>Kind(w)=="Chart"&&!IsModernData(w)
            && A(w,"plotMode","line")=="line" && Series(w).Length==0
            && !Studio.Dynamic(w,"bg") && w.Parent?.Name=="Screen"
            && Number(w,"grid")==0 && Number(w,"axisLabels")==0
            && Number(w,"axisTicks")==0 && Number(w,"openAnim")==0
            && w.Attribute("movable")==null && !w.Elements("Event").Any()
            && w.Attribute("relativeTo")==null;
        static bool CanvasChart(XElement w)=>IsModernData(w)||SimplePlot(w);
        string ModernSampleType=>root.Descendants("Chart").Any(w=>IsModernData(w)&&Number(w,"max",100)>255)?"uint16_t":"uint8_t";
        string SampleType(XElement w)=>IsModernData(w)?ModernSampleType:
            SimplePlot(w)?Number(w,"max",100)>255?"uint16_t":"uint8_t":"int32_t";

        void EmitSimplePlot(XElement w)
        {
            var n=names[w];
            long count=Number(w,"points",60),min=Number(w,"min"),span=Number(w,"max",100)-min;
            long thickness=Number(w,"lineWidth",2),alpha=Number(w,"fillAlpha",40);
            string color=Rgb(w,"color","#14B8A6");
            Begin(Doc("绘制紧凑折线图","按当前分块裁剪，采样值已限幅。只处理与刷新行相交的线段和填充。","无",
                "[in,out] s 当前显示分块","[in] a 控件可见区","[in] o 图表画布"),
                $"static void paint_{n}(sgl_surf_t *s, sgl_area_t *a, sgl_obj_t *o)",false);
            Init($"sgl_draw_fill_rect(s,a,&o->coords,0,{Rgb(w,"bg","#334155")},255);");
            Init("int width=a->x2-a->x1, height=a->y2-a->y1;");
            Init("if (width<=0 || height<=0) return;");
            Init($"sgl_draw_line_t seg={{.alpha=255,.color={color},.width={thickness}}};");
            Init($"int at=head_{n};");
            Init($"int x=a->x1, y=a->y2-(samples_{n}[at]-{min})*height/{span};");
            Init($"for(int i=1;i<{count};++i) {{");
            Init($"    if(++at=={count}) at=0;");
            Init($"    int nx=a->x1+i*width/{count-1}, ny=a->y2-(samples_{n}[at]-{min})*height/{span};");
            Init("    int top=sgl_min(y,ny),bottom=sgl_max(y,ny);");
            if(Flag(w,"fill",true)=="true"&&alpha>0){
                Init("    if(top<=s->y2){");
                Init("        int dx=nx-x;");
                Init("        if(bottom<=s->y1){");
                Init("            sgl_area_t band={.x1=x+(dx!=0),.x2=nx,.y1=s->y1,.y2=a->y2};");
                Init($"            sgl_draw_fill_rect(s,a,&band,0,seg.color,{alpha});");
                Init("        } else for(int k=dx?1:0;k<=dx;++k){");
                Init("            int h=dx?y+(ny-y)*k/dx:y;");
                Init($"            if(h<=s->y2) sgl_draw_fill_vline(s,a,x+k,h,a->y2,1,seg.color,{alpha});");
                Init("        }");
                Init("    }");
            }
            Init($"    if(top<=s->y2+{thickness+1} && bottom>=s->y1-{thickness+1}) {{");
            Init("        seg.x1=x; seg.y1=y; seg.x2=nx; seg.y2=ny;");
            Init("        sgl_draw_line(s,a,&seg);");
            Init("    }");
            Init("    x=nx; y=ny;");
            Init("}");
            End();
        }
    }
}
