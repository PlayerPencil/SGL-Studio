using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        XElement[] themed=[];
        bool hasThemeKeys;
        static bool HasStyle(XElement w,string state)=>ThemeResolver.Channels.TryGetValue(Kind(w),out var channels)
            &&channels.Any(k=>w.Attribute(ThemeResolver.Field(state,k))!=null);
        static bool ThemeEventNeeded(XElement w)=>HasStyle(w,"Pressed")&&
            !(Kind(w) is "Switch" or "Slider" or "Checkbox"&&Bind(w)!=""&&!TwoWay(w))||
            (Kind(w) is "Switch" or "Checkbox" && HasStyle(w,"Checked")&&Bind(w)==""&&w.Attribute("checked")==null);
        static bool ThemeUsesFormula(XElement w)=>ThemeResolver.Conditions.Any(k=>Studio.Dynamic(w,k))||
            (HasStyle(w,"Checked")&&Kind(w) is "Switch" or "Checkbox"&&Bind(w)!="");
        void PrepareThemes(){
            themed=widgets.Where(w=>ThemeResolver.Channels.ContainsKey(Kind(w))&&
                (w.Attribute("enabled")!=null||ThemeResolver.States.Any(s=>HasStyle(w,s)))).ToArray();
            hasThemeKeys=themed.Any(w=>w.Attribute("focusOrder")!=null);
            if(themed.Length==0)return;
            C("static void ui_refresh_theme(void);");
            foreach(var w in themed){
                if(HasStyle(w,"Pressed"))C($"static bool held_{names[w]};");
                if(w.Attribute("enabled")!=null)C($"static uint8_t input_flags_{names[w]};");
            }
        }
        void RefreshTheme(){if(themed.Length!=0)Init("ui_refresh_theme();");}
        // The stock input routine has several valid early returns. Refresh once after every path.
        void BeforeThemeInput(){if(hasThemeKeys)C("#define ui_input(key) ui_theme_key_dispatch(key)");}
        void AfterThemeInput(){
            if(!hasThemeKeys)return;
            C("#undef ui_input");
            Begin(Doc("分发输入并刷新状态","完成原生按键处理后同步焦点和编辑配色。","无","[in] key 方向、确认或取消事件"),
                "void ui_input(ui_input_key_t key)",false);
            Init("ui_theme_key_dispatch(key);");
            RefreshTheme();End();
        }
        void ThemeEvent(XElement w){
            if(!themed.Contains(w))return;
            string n=names[w];
            if(HasStyle(w,"Pressed")){
                Init($"if (type == SGL_EVENT_PRESSED) held_{n} = true;");
                Init($"if (type == SGL_EVENT_RELEASED || type == SGL_EVENT_UNFOCUSED || type == SGL_EVENT_KEY_CANCEL || type == SGL_EVENT_CLICKED || type == SGL_EVENT_LONG_CLICKED) held_{n} = false;");
            }
            if(ThemeEventNeeded(w))Init("if (type == SGL_EVENT_PRESSED || type == SGL_EVENT_RELEASED || type == SGL_EVENT_UNFOCUSED || type == SGL_EVENT_KEY_CANCEL || type == SGL_EVENT_CLICKED || type == SGL_EVENT_LONG_CLICKED) ui_refresh_theme();");
        }
        string ThemeFlag(XElement w,string key,string fallback="false"){
            if(w.Attribute(key)==null)return fallback;
            return Studio.Dynamic(w,key)?"("+new Formula(A(w,key),vars).Emit()+" != 0)":Flag(w,key);
        }
        void EmitThemes(){
            if(themed.Length==0)return;
            Begin(Doc("同步交互状态","仅处理声明了状态样式或可用性条件的控件，按状态优先级覆盖各颜色通道。"),
                "static void ui_refresh_theme(void)",false);
            Init("if (!ui_ready) return;");
            if(BatchTheme){
                C("#if UI_BATCH_BINDINGS");
                Init($"if (ui_batch_depth) {{ ui_pending[{vars.Length/8}] |= UI_BIT({vars.Length+1}); return; }}");
                C("#endif");
            }
            foreach(var w in themed){
                if(Lazy)Init($"if ({names[w]}) {{");
                string n=names[w],kind=Kind(w),api=kind.ToLowerInvariant();
                string available=ThemeFlag(w,"enabled","true");
                if(w.Attribute("enabled")!=null){
                    string flags="input_flags_"+n;
                    Init($"if (!{flags}) {flags} = (uint8_t)(8u | (sgl_obj_is_clickable({n}) ? 1u : 0u) | (sgl_obj_is_movable({n}) ? 2u : 0u) | (sgl_obj_is_flexible({n}) ? 4u : 0u));");
                    Init($"if (!({available}) && !({flags} & 16u)) {{");
                    Init($"    {flags} |= 16u;");
                    if(HasStyle(w,"Pressed"))Init($"    held_{n} = false;");
                    Init($"    sgl_obj_set_unmovable({n});");
                    Init($"    sgl_obj_set_unclickable({n});");
                    if(w.Attribute("focusOrder")!=null){
                        Init($"    if (ui_group && ui_group->focused >= 0 && ui_group->obj[ui_group->focused] == {n}) {{");
                        Init($"        sgl_obj_clear_focused({n});");
                        Init("        ui_group->focused = -1;");
                        Init("        ui_group->editing = ui_group->pressed = 0;");
                        Init("    }");
                    }
                    Init($"    sgl_obj_set_dirty({n});");
                    Init($"}} else if (({available}) && ({flags} & 16u)) {{");
                    Init($"    {flags} &= 15u;");
                    Init($"    if ({flags} & 1u) sgl_obj_set_clickable({n});");
                    Init($"    if ({flags} & 2u) sgl_obj_set_movable({n});");
                    Init($"    if ({flags} & 4u) sgl_obj_set_flexible({n});");
                    Init($"    sgl_obj_set_dirty({n});");
                    Init("}");
                }
                string Checked(){
                    if(kind is not ("Switch" or "Checkbox"))return "false";
                    return Bind(w)!=""?$"ui_get_{Bind(w)}()":$"sgl_{api}_get_status({n})";
                }
                string Condition(string s)=>s switch{
                    "Disabled"=>$"!({available})",
                    "Error"=>ThemeFlag(w,"error"),
                    "Warning"=>ThemeFlag(w,"warning"),
                    "Checked"=>ThemeFlag(w,"checked",Checked()),
                    "Pressed"=>$"held_{n}",
                    "Editing"=>w.Attribute("focusOrder")==null?"false":$"(ui_group && ui_group->editing && sgl_obj_is_focused({n}))",
                    _=>$"sgl_obj_is_focused({n})"
                };
                foreach(string channel in ThemeResolver.Channels[kind]){
                    var states=ThemeResolver.States.Reverse().Where(s=>w.Attribute(ThemeResolver.Field(s,channel))!=null).ToArray();
                    if(states.Length==0)continue;
                    var method=(kind,channel) switch{
                        (_,"knobColor")=>"knob_color",(_,"borderColor")=>"border_color",
                        ("Button" or "Rect","bg")=>"color",("Slider" or "Progress","bg")=>"track_color",
                        ("Slider" or "Progress","color")=>"fill_color",("Checkbox","bg")=>"box_color",
                        ("Button" or "Label" or "Checkbox","color")=>"text_color",(_,"bg")=>"bg_color",_=>"color"
                    };
                    var fallback=(kind,channel) switch{
                        ("Button","bg")=>"#2563EB",("Rect" or "Checkbox","bg")=>"#1E293B",
                        (_,"bg")=>"#334155",("Button" or "Label","color")=>"#FFFFFF",
                        (_,"knobColor")=>"#FFFFFF",(_,"borderColor")=>"#000000",_=>"#14B8A6"
                    };
                    string Setter(string key)=>$"sgl_{api}_set_{method}({n}, "+
                        (Studio.Dynamic(w,key)?new Formula(A(w,key),vars,true).Emit():Rgb(w,key,fallback))+");";
                    var prefix="";
                    foreach(var state in states){
                        Init($"{prefix}if ({Condition(state)}) {Setter(ThemeResolver.Field(state,channel))}");
                        prefix="else ";
                    }
                    if(kind=="Label"&&channel=="bg"&&w.Attribute("bg")==null)
                        Init($"else {{ ((sgl_label_t *){n})->bg_flag = 0; sgl_obj_set_dirty({n}); }}");
                    else Init("else "+Setter(channel));
                }
                if(Lazy)Init("}");
            }
            End();
        }
    }
}
