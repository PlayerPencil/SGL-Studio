using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        bool Routed=>Lazy || Studio.Tasks(root).Any(t=>A(t,"scope")=="once") || screens.Attribute("history")!=null || screens.Elements().Elements().Any(Studio.IsActionBlock)
            || screens.Descendants("Event").Concat(Studio.Tasks(root)).Elements().Any(a=>Kind(a) is "Push" or "Back" or "Home");

        void EmitRouter(int focusCount)
        {
            var pages=screens.Elements("Screen").ToList();
            var startup=pages.FindIndex(p=>Id(p)==A(screens,"startup"));
            var capacity=Number(screens,"history",4);
            string type=pages.Count<=255?"uint8_t":"uint16_t";
            H("#define UI_HAS_ROUTER 1");
            C($"static {type} ui_history[{capacity}], ui_current={pages.Count};");
            C("static uint8_t ui_depth;");
            C("static bool ui_transitioning;");
            if(Lazy)PageMemory(pages,type);
            Begin(Doc("切换活动页","先执行离开动作，再切换焦点组并执行进入动作。重入与重复跳转会被忽略。","无","[in] next 页面索引"),$"static void ui_route({type} next)",false);
            Init("if (!ui_ready || ui_transitioning || next==ui_current) return;");
            Init("ui_transitioning=true;");
            if(Lazy)Init("if (!ui_ensure(next)) { ui_transitioning=false; return; }");
            for(int i=0;i<pages.Count;i++){
                if(pages[i].Element("OnLeave") is not XElement leave)continue;
                Init($"if (ui_current=={i}) {{");
                Actions(leave,pages[i]);Init("}");
            }
            foreach(var t in Studio.Tasks(root).Where(t=>A(t,"scope")=="once"))
                Init($"if (ui_current=={pages.FindIndex(p=>Id(p)==A(t,"screen"))}) task_{Id(t)}_active=false;");
            if(Lazy){
                if(Number(screens,"cachePages")>0)Init("ui_touch(next);");
                Init("ui_collect_pending=true;");
            }
            Init("ui_current=next;");
            Init("switch(next) {");
            for(int i=0;i<pages.Count;i++){
                var page=pages[i];
                Init($"case {i}:");
                Init($"sgl_screen_load({names[page]});");
                if(focusCount>0)LoadKeys(page);
                else if(Lazy&&widgets.Any(w=>Kind(w)=="CoverFlow")){
                    var cover=InPage(page).LastOrDefault(w=>Kind(w)=="CoverFlow");
                    Init("sgl_key_group_load(ui_idle_group);");
                    if(cover!=null){
                        var group=$"((sgl_coverflow_t *){names[cover]})->group";
                        Init($"if ({group}) {{ sgl_key_group_load({group}); {group}->editing=1; }}");
                    }
                }
                if(page.Element("OnEnter") is XElement enter)Actions(enter,page);
                Init("break;");
            }
            Init("}");
            RefreshTheme();
            Init("ui_transitioning=false;");
            End();
            Begin(Doc("回到首页","清除所有返回记录。"),"void ui_home(void)");
            Init("if (!ui_ready || ui_transitioning) return;");
            if(Lazy)Init($"if (!ui_ensure({startup})) return;");
            Init($"ui_depth=0; ui_route({startup});");End();
            Begin(Doc("返回上一页","没有历史时返回首页。"),"void ui_back(void)");
            Init("if (!ui_ready || ui_transitioning) return;");
            if(Lazy)Init($"if (!ui_ensure(ui_depth ? ui_history[ui_depth-1] : {startup})) return;");
            Init($"ui_route(ui_depth ? ui_history[--ui_depth] : {startup});");End();
            Begin(Doc("读取返回层数","用于显示返回按钮状态。","已记录的页面数"),"uint8_t ui_history_depth(void)");
            Init("return ui_depth;");End();
            Begin(Doc("记录来源页并跳转","只保存固定长度的页面编号，满时淘汰最早的一项。","无","[in] next 页面索引"),$"static void ui_route_push({type} next)",false);
            Init("if (!ui_ready || ui_transitioning || next==ui_current) return;");
            if(Lazy)Init("if (!ui_ensure(next)) return;");
            Init($"if (ui_depth=={capacity}) {{");
            Init("    for (unsigned i=1; i<ui_depth; ++i) ui_history[i-1]=ui_history[i];");
            Init("    --ui_depth;");
            Init("}");
            Init("ui_history[ui_depth++]=ui_current;");
            Init("ui_route(next);");End();
            for(int i=0;i<pages.Count;i++){
                var id=Id(pages[i]);
                Begin(Doc($"显示页面 {id}","替换当前页面，保留原有返回栈。"),$"void ui_show_{id}(void)");
                Init($"ui_route({i});");End();
                Begin(Doc($"进入页面 {id}","记录来源页以便返回。"),$"void ui_push_{id}(void)");
                Init($"ui_route_push({i});");End();
            }
        }
    }
}
