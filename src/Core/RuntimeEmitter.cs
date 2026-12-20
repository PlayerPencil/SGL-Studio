using System.Xml.Linq;
using System.Text.RegularExpressions;
namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        XElement[] dynamicWidgets=[];
        readonly HashSet<string> dynamicInputs=[];
        int DynamicId(string name)=>Array.FindIndex(vars,v=>A(v,"name")==name)+1;
        static string Flag(XElement e,string k,bool fallback=false)=>A(e,k,fallback?"true":"false") is "true" or "1"?"true":"false";
        static string[] Series(XElement w)=>A(w,"series").Split(',',StringSplitOptions.RemoveEmptyEntries);
        XElement FindTarget(XElement page,string id)=>widgets.First(w=>w.Ancestors("Screen").First()==page && Id(w)==id);
        void Appearance(XElement w,string api)
        {
            if(api=="linechart")return; // SetupSeries emits chart-specific appearance.
            var n=names[w];
            foreach(var (attr,key) in new[]{("alpha","alpha"),("mainAlpha","main_alpha"),("borderAlpha","border_alpha"),("borderWidth","border_width"),("fillGap","fill_gap"),("fillRadius","fill_radius"),("fillWidth","fill_width"),("fillAlpha","fill_alpha"),("trackAlpha","track_alpha"),("knobMargin","knob_margin")})
                if(w.Attribute(attr)!=null&&!Studio.Dynamic(w,attr))Init($"sgl_{api}_set_{key}({n}, {Number(w,attr)});");
            foreach(var (attr,key) in new[]{("knobColor","knob_color"),("borderColor","border_color")})
                if(w.Attribute(attr)!=null)Init($"sgl_{api}_set_{key}({n}, {Rgb(w,attr,"#ffffff")});");
            if(w.Attribute("pixmap")!=null)Init($"sgl_{api}_set_pixmap({n}, &{A(w,"pixmap")});");
            if(w.Attribute("offsetX")!=null)Init($"sgl_label_set_text_offset({n}, {Number(w,"offsetX")});");
            if(Number(w,"scrollSpeed")>0)Init($"sgl_label_set_long_mode({n}, {Number(w,"scrollSpeed")}, true);");
            if(api=="slider"){
                if(A(w,"direction")=="vertical")Init($"sgl_slider_set_direct({n}, SGL_DIRECT_VERTICAL);");
                if(w.Attribute("thickness")!=null)Init($"sgl_slider_set_thickness({n}, {Number(w,"thickness")});");
            }
            if(api=="line"&&Flag(w,"dashed")=="true"){
                Init($"sgl_line_set_dashed({n}, 1);");
                Init($"sgl_line_set_dash_pattern({n}, {Number(w,"dash",4)}, {Number(w,"gap",3)});");
            }
        }
        void SetupSeries(XElement w,string primary)
        {
            var n=names[w];var colors=A(w,"seriesColors").Split(',',StringSplitOptions.RemoveEmptyEntries);
            string mode=A(w,"plotMode") switch{"points"=>"SCATTER","both"=>"LINE_AND_POINT",_=>"LINE"};
            if(Flag(w,"axisLabels")=="true"){
                foreach(var axis in new[]{"X","Y"})Init($"sgl_linechart_set_axis_label_font({n}, SGL_LINECHART_AXIS_{axis}, &{A(w,"font","consolas14")});");
                Init($"sgl_linechart_set_plot_area_rel({n}, 32, 2, {Math.Max(1,Number(w,"width")-36)}, {Math.Max(1,Number(w,"height")-20)});");
            }
            if(w.Attribute("borderColor")!=null)Init($"sgl_linechart_set_border_color({n}, {Rgb(w,"borderColor","#FFFFFF")});");
            if(w.Attribute("openAnim")!=null)Init($"sgl_linechart_enable_open_anim({n}, {Flag(w,"openAnim")});");
            foreach(var key in new[]{"x","y"}){
                string axis="SGL_LINECHART_AXIS_"+key.ToUpperInvariant();
                if(w.Attribute("gridColor")!=null || w.Attribute("gridAlpha")!=null)
                    Init($"sgl_linechart_set_axis_grid_color({n}, {axis}, {Rgb(w,"gridColor","#64748B")}, {Number(w,"gridAlpha",255)});");
                if(w.Attribute("gridDashed")!=null)Init($"sgl_linechart_set_axis_grid_style({n}, {axis}, {Number(w,"gridDashed")});");
                if(w.Attribute("axisColor")!=null)Init($"sgl_linechart_set_axis_label_color({n}, {axis}, {Rgb(w,"axisColor","#FFFFFF")}, 255);");
                if(w.Attribute("axisTicks")!=null)Init($"sgl_linechart_enable_axis_ticks({n}, {axis}, {Flag(w,"axisTicks")});");
                if(w.Attribute(key+"Step")!=null)Init($"sgl_linechart_set_axis_step({n}, {axis}, {Number(w,key+"Step")});");
            }
            string[] defaults=["#60A5FA","#FFB460","#EF476F","#C084FC","#ACC654","#EF7498","#FDE047"];
            for(int j=0;j<=Series(w).Length;j++){
                string color=primary;
                if(j>0){
                    var b=Convert.FromHexString((colors.ElementAtOrDefault(j-1)??defaults[j-1])[1..]);
                    color=$"sgl_rgb({b[0]}, {b[1]}, {b[2]})";
                    Init($"sgl_linechart_set_series_y_array({n}, {j}, samples_{n}_{j}, {Number(w,"points",60)});");
                }
                Init($"sgl_linechart_set_series_mode({n}, {j}, SGL_LINECHART_SERIES_MODE_{mode});");
                Init($"sgl_linechart_set_series_line_color({n}, {j}, {color});");
                Init($"sgl_linechart_set_series_line_width({n}, {j}, {Number(w,"lineWidth",2)});");
                Init($"sgl_linechart_enable_series_fill({n}, {j}, {Flag(w,"fill",true)});");
                Init($"sgl_linechart_set_series_fill_color({n}, {j}, {color}, {Number(w,"fillAlpha",40)});");
                if(w.Attribute("pointSize")!=null || w.Attribute("pointShape")!=null){
                    string shape=A(w,"pointShape")=="square"?"SQUARE":"CIRCLE";
                    Init($"sgl_linechart_set_series_point_style({n}, {j}, SGL_LINECHART_POINT_SHAPE_{shape}, {Number(w,"pointSize",2)});");
                }
            }
        }
        void SampleGroup(XElement w)
        {
            var n=names[w];long count=Number(w,"points",60);
            Begin(Doc("同步多条采样曲线","任意序列更新时，为所有序列追加同一时刻的采样。"),$"static void sample_{n}(void)",false);
            int j=0;
            foreach(var key in Series(w).Prepend(Bind(w))){
                string arr=$"samples_{n}"+(j==0?"":$"_{j}");
                string val=key==""?Number(w,"value").ToString():$"ui_get_{key}()";
                Init("{");
                Init($"    int64_t point = {val};");
                Init($"    if (point < {Number(w,"min")}LL) point={Number(w,"min")}LL;");
                Init($"    if (point > {Number(w,"max",100)}LL) point={Number(w,"max",100)}LL;");
                if(j>0)Init($"    if (!ui_ready) for(unsigned i=0;i<{count};i++) {arr}[i]=(int32_t)point;");
                if(CanvasChart(w))Init($"    {arr}[head_{n}]=({SampleType(w)})point;");
                else{
                    Init($"    for(unsigned i=1;i<{count};i++) {arr}[i-1]={arr}[i];");
                    Init($"    {arr}[{count-1}]=(int32_t)point;");
                }
                Init("}");j++;
            }
            if(CanvasChart(w))Init($"head_{n}=head_{n}=={count-1}?0:head_{n}+1;");
            Init((Lazy?$"if ({n}) ":"")+(CanvasChart(w)?$"sgl_obj_set_dirty({n});":$"sgl_linechart_update({n});"));End();
        }
        void FixedLabel(XElement w,string value)
        {
            var fmt=Regex.Replace(A(w,"format","%d"),"%[%du]",m=>m.Value=="%%"?"%%":"%s");
            Init("{");
            Init($"    int64_t val = {value}; uint32_t mag = (uint32_t)(val<0?-val:val);");
            Init("    char digits[18]; char *p = digits + sizeof(digits); *--p=0;");
            Init($"    for (unsigned k=0;k<{Number(w,"decimals")};k++) {{ *--p=(char)('0'+mag%10); mag/=10; }}");
            Init("    *--p='.'; do { *--p=(char)('0'+mag%10); mag/=10; } while(mag);");
            Init("    if(val<0) *--p='-';");
            Init($"    sgl_label_set_text_fmt({names[w]}, {Literal(fmt)}, p);");
            Init("}");
        }
        void ComplexVariable(XElement v)
        {
            string key=Var(v);
            if(A(v,"type")=="string"){
                C("#include <string.h>");
                C($"static char data_{key}[{Number(v,"capacity")}] = {Literal(A(v,"value"))};");
                Begin(Doc($"读取 {key}","返回内部 UTF-8 缓冲区。","当前字符串"),$"const char *ui_get_{key}(void)");
                Init($"return data_{key};");End();
                var bound=widgets.Where(w=>Bind(w)==key).ToList();
                if(bound.Count>0){
                    Begin(Doc("刷新字符串","同步所有绑定的文本。"),$"static void refresh_{key}(void)",false);
                    foreach(var w in bound)Init((Lazy?$"if ({names[w]}) ":"")+$"sgl_label_set_text({names[w]}, data_{key});");End();
                }
                Begin(Doc($"写入 {key}","过长的内容保留原值。","无","[in] value 以零结尾的 UTF-8 字符串"),$"void ui_set_{key}(const char *value)");
                Init($"if (!value || strlen(value)>=sizeof(data_{key}) || !strcmp(value,data_{key})) return;");
                Init($"memmove(data_{key},value,strlen(value)+1);");
                Changed(key,bound.Count>0);End();
            }else{
                var items=A(v,"value").Split(',').Select(int.Parse).ToArray();
                C($"static int32_t data_{key}[] = {{ {string.Join(",",items)} }};");
                Begin(Doc($"读取 {key}","越界读返回零。","元素值","[in] index 从零开始的下标"),$"int32_t ui_get_{key}(int64_t index)");
                Init($"return index>=0 && index<{items.Length} ? data_{key}[index] : 0;");End();
                Begin(Doc($"写入 {key}","越界写入无效。","无","[in] index 元素下标","[in] value 新值"),$"void ui_set_{key}(int64_t index, int32_t value)");
                Init($"if (index<0 || index>={items.Length}) return;");
                Init($"if (data_{key}[index]==value) return;");
                Init($"data_{key}[index]=value;");
                Changed(key,false);End();
            }
        }
        void PrepareBindings()
        {
            dynamicWidgets=widgets.Where(w=>ThemeUsesFormula(w)||Studio.DynamicKeys.Any(k=>Studio.Dynamic(w,k))||w.Attribute("images")!=null).ToArray();
            foreach(var widget in dynamicWidgets){
                foreach(var field in Studio.DynamicKeys.Concat(ThemeResolver.Conditions).Where(k=>Studio.Dynamic(widget,k)))
                    dynamicInputs.UnionWith(new Formula(A(widget,field),vars,field is "color" or "bg").Dependencies);
                if(HasStyle(widget,"Checked")&&Bind(widget)!="")dynamicInputs.Add(Bind(widget));
            }
            if(dynamicWidgets.Length==0&&!root.Descendants().Any(a=>a.Name.LocalName is "Increment" or "Set" && (Studio.Dynamic(a,"value")||Studio.Dynamic(a,"index"))))return;
            Begin(Doc("数值限幅","中间结果限制在有符号 32 位。","限幅后的值","[in] x 运算结果"),"static inline int64_t ui_sat(int64_t x)",false);
            Init("return x>INT32_MAX ? INT32_MAX : x<INT32_MIN ? INT32_MIN : x;");End();
            foreach(var (name,op) in new[]{("divsafe","/"),("modsafe","%")}){
                Begin(Doc("安全整数计算","除数为零时返回零。","运算结果","[in] a 被除数","[in] b 除数"),$"static inline int64_t ui_{name}(int64_t a,int64_t b)",false);
                Init($"return b ? ui_sat(a {op} b) : 0;");End();
            }
            if(dynamicWidgets.Length==0)return;
            Begin(Doc("刷新表达式","只刷新依赖变动变量的控件，初始化和建页时全量刷新。","无","[in] input 变量序号，从 1 开始，0 表示全部"),"static void ui_refresh_dynamic(unsigned input)",false);
            foreach(var w in dynamicWidgets){
                string n=names[w];
                var inputs=Studio.DynamicKeys.Where(k=>Studio.Dynamic(w,k))
                    .SelectMany(k=>new Formula(A(w,k),vars,k is "color" or "bg").Dependencies)
                    .Select(DynamicId).Distinct().Order();
                string guard=string.Join(" || ",inputs.Select(i=>$"UI_CHANGED({i})").Prepend("!input"));
                string loaded=Lazy?n+" && ":"";
                Init($"if ({loaded}({guard})) {{");
                foreach(var k in Studio.DynamicKeys){
                    bool color=k is "color" or "bg";
                    // The theme emitter resolves the dynamic base and state override together.
                    if(color && themed.Contains(w) && ThemeResolver.States.Any(state=>w.Attribute(ThemeResolver.Field(state,k))!=null))continue;
                    if(!Studio.Dynamic(w,k)&&!(k=="imageIndex"&&w.Attribute("images")!=null))continue;
                    string value=Studio.Dynamic(w,k)?new Formula(A(w,k),vars,color).Emit():Number(w,k).ToString();
                    bool cache=k is "expr" or "imageIndex";
                    if(cache){
                        Init("{");
                        Init($"static int32_t previous; int32_t current=(int32_t)({value});");
                        Init("if (!input || previous!=current) { previous=current;");
                        value="current";
                    }
                    if(Kind(w)=="Arc"){
                        if(k=="visible")Init($"if ({value}) sgl_obj_set_visible(track_{n}); else sgl_obj_set_hidden(track_{n});");
                        if(k is "x" or "y")Init($"sgl_obj_set_pos_{k}(track_{n}, (int16_t)({value}));");
                    }
                    switch(k){
                        case "alpha":
                            string alphaApi=Kind(w)=="Image"?"img":ExtraApi(w);
                            Init($"{{ int64_t opacity={value}; sgl_{alphaApi}_set_alpha({n}, (uint8_t)(opacity<0 ? 0 : opacity>255 ? 255 : opacity)); }}");
                            break;
                        case "visible":Init($"if ({value}) sgl_obj_set_visible({n}); else sgl_obj_set_hidden({n});");break;
                        case "x":case "y": Init($"sgl_obj_set_pos_{k}({n}, (int16_t)({value}));");break;
                        case "expr":Update(w,value);break;
                        case "imageIndex":
                            Init($"switch ({value}) {{");int j=0;
                            foreach(var id in A(w,"images").Split(','))Init($"case {j++}: sgl_img_set_pixmap({n}, &{id}); break;");
                            Init($"default: sgl_img_set_pixmap({n}, &{A(w,"src")}); break;");Init("}");break;
                        default:
                            string prop=(Kind(w),k) switch{
                                ("Label" or "Button","color")=>"text_color",("Rect" or "Button","bg")=>"color",
                                ("Progress" or "Slider","bg")=>"track_color",("Progress" or "Slider","color")=>"fill_color",
                                (_,"bg")=>"bg_color",_=>"color"};
                            string api=Kind(w)=="Chart"?"linechart":Kind(w).ToLowerInvariant();
                            if(Kind(w)=="Arc"&&k=="bg")Init($"sgl_arc_set_color(track_{n}, {value});");
                            else if(IsModernData(w))ModernDataBackground(w,value);
                            else Init($"sgl_{api}_set_{prop}({n}, {value});");break;
                    }
                    if(cache)Init("} }");
                }
                Init("}");
            }
            RefreshTheme();
            End();
        }
        void EmitTasks()
        {
            var tasks=Studio.Tasks(root).ToList();
            if(tasks.Count==0&&!Lazy)return;
            H("#define UI_HAS_TICK 1");
            foreach(var t in tasks){
                C($"static bool task_{Id(t)}_active = {Flag(t,"autoplay",true)};");
                C($"static uint32_t task_{Id(t)}_time;");
            }
            bool diagnostics=tasks.Any(t=>Flag(t,"repeat",Kind(t)!="Animation")=="true");
            if(diagnostics){
                C("static uint32_t ui_skipped;");
                Begin(Doc("读取累计合并周期数","周期任务超过补算上限的次数，计数饱和，非周期任务不计入。","累计值"),"uint32_t ui_missed_periods(void)");
                Init("return ui_skipped;");End();
            }
            Begin(Doc("推进定时任务与动画","在 UI 线程中按实际经过时间调用。默认合并超期周期，按任务设置限制补算次数。","无","[in] ms 距上次更新的毫秒数"),"void ui_tick(uint32_t ms)");
            Init("if (!ui_ready || !ms) return;");
            if(Lazy)Init("ui_collect();");
            foreach(var t in tasks){
                bool anim=Kind(t)=="Animation";
                var page=screens.Elements().First(x=>Id(x)==A(t,"screen"));
                var delay=Number(t,"delay");var duration=Number(t,anim?"duration":"interval");var period=duration+delay;
                var key="task_"+Id(t);
                string scope=A(t,"scope");
                string active=scope switch{
                    "global"=>"",
                    "shared"=>" && ("+string.Join(" || ",screens.Elements().Where(p=>A(t,"screens").Split(',').Contains(Id(p))).Select(p=>$"sgl_screen_act()=={names[p]}"))+")",
                    "page" or "once"=>$" && sgl_screen_act()=={names[page]}",
                    _=>A(screens,"schedule")=="active"?$" && sgl_screen_act()=={names[page]}":""
                };
                if(Lazy&&scope is not ("global" or "shared"))active+=$" && {names[page]}";
                Init($"if ({key}_active{active}) {{");
                Init($"    uint64_t elapsed = (uint64_t){key}_time + ms;");
                if(anim){
                    string n=names[FindTarget(page,A(t,"target"))],prop=A(t,"property");
                    var target=FindTarget(page,A(t,"target"));
                    string api=Kind(target)=="Image"?"img":ExtraApi(target);
                    string fn=prop switch{"alpha"=>$"sgl_{api}_set_alpha","x" or "y"=>"sgl_obj_set_pos_"+prop,_=>"sgl_obj_set_"+prop};
                    Init(delay==0?"    {":$"    if (elapsed >= {delay}u) {{");
                    Init($"        int64_t p = elapsed >= {period}u ? 10000 : (int64_t)((elapsed-{delay}u)*10000u/{duration}u);");
                    switch(A(t,"path")){
                        case "easeIn":Init("        p=p*p/10000;");break;
                        case "easeOut":Init("        p=10000-(10000-p)*(10000-p)/10000;");break;
                        case "easeInOut":Init("        p=p*p*(30000-2*p)/100000000;");break;
                    }
                    Init($"        {fn}({n}, (int32_t)({Number(t,"from")} + ({Number(t,"to")-Number(t,"from")}LL)*p/10000));");
                    Init("    }");
                }
                Init($"    if (elapsed >= {period}u) {{");
                Init($"        {key}_time = (uint32_t)(elapsed % {period}u);");
                bool repeat=Flag(t,"repeat",!anim)=="true";
                long limit=Number(t,"catchUp",1);
                if(!repeat)Init($"        {key}_active=false;");
                else{
                    Init($"        uint64_t due=elapsed/{period}u;");
                    Init($"        if (due>{limit}u) {{ uint64_t total=ui_skipped+due-{limit}u; ui_skipped=total>UINT32_MAX?UINT32_MAX:(uint32_t)total; }}");
                    if(limit>1)Init($"        unsigned runs=due>{limit}u?{limit}u:(unsigned)due; do {{");
                }
                Actions(t,page);
                if(limit>1)Init($"        }} while (--runs && {key}_active{active});");
                Init($"    }} else {key}_time=(uint32_t)elapsed;");
                Init("}");
            }
            End();
            Begin(Doc("使用单调毫秒时钟推进任务","请先把调用方的时标初始化为当前时间，之后每轮调用一次，间隔必须小于一次回绕。不可与 ui_tick 重复推进。","无","[in,out] last 调用方保存的上次时标","[in] now 当前 32 位毫秒时标"),"void ui_tick_at(uint32_t *last, uint32_t now)");
            Init("if (!last) return;");
            Init("uint32_t delta=now-*last; *last=now; ui_tick(delta);");End();
        }
    }
}
