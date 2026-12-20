using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        static bool Streaming(XElement w)=>Kind(w) is "Chart" or "Scope" or "Curve";
        bool Direct(string key)=>widgets.Any(w=>Bind(w)==key&&!Streaming(w));
        bool CanBatch=>vars.Length>0&&widgets.Any(w=>Bind(w)!=""||Studio.DynamicKeys.Concat(ThemeResolver.Conditions).Any(k=>Studio.Dynamic(w,k)));

        bool BatchTheme=>themed.Any(ThemeEventNeeded)||hasThemeKeys;
        void PrepareBatch()
        {
            H("#ifndef UI_BATCH_BINDINGS");
            H($"#define UI_BATCH_BINDINGS {(CanBatch?1:0)}");
            H("#endif");
            C("#if UI_BATCH_BINDINGS");
            int bits=vars.Length+(BatchTheme?1:0);
            C($"static uint8_t ui_pending[{Math.Max(1,(bits+7)/8)}];");
            C("static uint32_t ui_batch_depth;");
            C("#define UI_BIT(i) (1u << (((i)-1u)&7u))");
            C("#define UI_PENDING(i) (ui_pending[((i)-1u)/8u] & UI_BIT(i))");
            C($"#define UI_BATCH_INPUT {vars.Length+1}u");
            C("#define UI_CHANGED(i) (input==(i) || (input==UI_BATCH_INPUT && UI_PENDING(i)))");
            C("#else");
            C("#define UI_CHANGED(i) (input==(i))");
            C("#endif");
        }

        void Changed(string key,bool direct)
        {
            bool dynamic=dynamicInputs.Contains(key);
            if(!direct&&!dynamic)return;
            int id=DynamicId(key);
            C("#if UI_BATCH_BINDINGS");
            Init($"if (ui_ready && ui_batch_depth) {{ ui_pending[{(id-1)/8}] |= UI_BIT({id}); return; }}");
            C("#endif");
            if(dynamic)Init($"if (ui_ready) ui_refresh_dynamic({id});");
            if(direct)Init($"if (ui_ready) refresh_{key}();");
        }

        void EmitBatch()
        {
            H("#if UI_BATCH_BINDINGS");
            C("#if UI_BATCH_BINDINGS");
            Begin(Doc("开始批量更新","允许成对嵌套。模型和曲线采样立即更新，其他绑定延迟到最外层结束。请勿跨帧或在批次内切换页面。"),"void ui_begin_update(void)");
            Init("++ui_batch_depth;");End();
            Begin(Doc("提交批量更新","按最终模型值刷新依赖项。未配对的结束调用无效。"),"void ui_end_update(void)");
            Init("if (!ui_batch_depth || --ui_batch_depth) return;");
            if(dynamicInputs.Count>0){
                string changes=string.Join(" || ",dynamicInputs.Select(DynamicId).Distinct().Order().Select(i=>$"UI_PENDING({i})"));
                Init($"if ({changes}) ui_refresh_dynamic(UI_BATCH_INPUT);");
            }
            if(BatchTheme){
                // A dynamic pass already applies the final theme, including pressed and focus state.
                Init((dynamicInputs.Count>0?"else ":"")+$"if (UI_PENDING({vars.Length+1})) ui_refresh_theme();");
            }
            foreach(var v in vars.Where(v=>Direct(Var(v))))
                Init($"if (UI_PENDING({DynamicId(Var(v))})) refresh_{Var(v)}();");
            Init("for (unsigned i=0;i<sizeof(ui_pending);++i) ui_pending[i]=0;");
            End();
            C("#endif");
            H("#else");
            H("#define ui_begin_update() ((void)0)");
            H("#define ui_end_update() ((void)0)");
            H("#endif");
        }
    }
}
