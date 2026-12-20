using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        bool building;
        bool Resident(XElement p)=>Flag(p,"resident",screens.Attribute("cachePages")==null)=="true";
        bool Lazy=>screens.Elements("Screen").Any(p=>!Resident(p));
        IEnumerable<XElement> InPage(XElement p)=>widgets.Where(w=>w.Ancestors("Screen").First()==p);

        void CreatePage(XElement page)
        {
            var n=names[page];
            Init($"{n} = sgl_obj_create(NULL);");
            Init($"if (!{n}) return;");
            Init($"sgl_page_set_color({n}, {Rgb(page, "bg", "#101828")});");
            if(page.Attribute("alpha")!=null)Init($"sgl_page_set_alpha({n}, {Number(page,"alpha")});");
            if(page.Attribute("pixmap")!=null)Init($"sgl_page_set_pixmap({n}, &{A(page,"pixmap")});");
            foreach(var w in InPage(page))Create(w);
        }

        void PageBuilders()
        {
            foreach(var p in screens.Elements("Screen")){
                Begin(Doc($"构建页面 {Id(p)}","仅在首次进入或被淘汰后执行。","创建成功时为真"),$"static bool ui_build_{Id(p)}(void)",false);
                building=true;
                CreatePage(p);
                building=false;
                foreach(var w in InPage(p).Where(w=>Bind(w)!=""&&Kind(w)!="Chart")){
                    string key=Bind(w);
                    if(vars.Any(v=>Var(v)==key&&A(v,"type")=="string"))Init($"sgl_label_set_text({names[w]}, data_{key});");
                    else {
                        if(Kind(w)=="Scope")Init("if (ui_ready) {");
                        Update(w,$"data_{key}");
                        if(Kind(w)=="Scope")Init("}");
                    }
                }
                Init("return true;");End();
            }
        }

        void PageMemory(List<XElement> pages,string type)
        {
            var limit=Number(screens,"cachePages");
            H("#define UI_HAS_PAGE_CACHE 1");
            if(widgets.Any(w=>Kind(w)=="CoverFlow")&&!pages.Any(page=>KeyItems(page).Length>0))
                C("static sgl_key_group_t *ui_idle_group;");
            C("static bool ui_collect_pending, ui_page_failed;");
            if(limit>0)C($"static uint8_t ui_age[{pages.Count}];");
            foreach(var p in pages)C($"static bool ui_build_{Id(p)}(void);");
            Begin(Doc("检查上次页面加载","加载失败时保留原页，检查 SGL 内存池和切换峰值。","上次创建失败为真"),"bool ui_page_load_failed(void)");
            Init("return ui_page_failed;");End();
            Begin(Doc("查询已分配页面数量","包含常驻页、活动页、缓存和等待回收的页面。","当前页数"),"unsigned ui_loaded_pages(void)");
            Init("return 0u"+string.Concat(pages.Select(p=>$" + ({names[p]} != NULL)"))+";");End();
            Begin(Doc("释放页面控件树","仅用于非活动页面。清理动画和绑定句柄。","无","[in] index 页面编号"),$"static void ui_drop({type} index)",false);
            Init("switch(index) {");
            for(int i=0;i<pages.Count;i++){
                var p=pages[i];
                Init($"case {i}:");
                if(InPage(p).Any(w=>Kind(w)=="CoverFlow")){
                    var fallback=pages.Any(page=>KeyItems(page).Length>0)?"ui_group":"ui_idle_group";
                    Init($"if (ui_page_failed) sgl_key_group_load({fallback});");
                }
                foreach(var w in InPage(p)){
                    var n=names[w];
                    // The pinned SGL chart destructors leave their separately allocated series to the caller.
                    if(Kind(w)=="Chart"&&!CanvasChart(w))Init($"if ({n}) sgl_linechart_set_series_count({n}, 0);");
                    if(Kind(w)=="BarChart")Init($"if ({n}) sgl_barchart_set_series_count({n}, 0);");
                    if(Kind(w)=="PieChart")Init($"if ({n}) sgl_piechart_set_slice_count({n}, 0);");
                    if(Kind(w) is "Menu" or "Switch" or "Chart" or "Roller" or "Dropdown" or "Slider")
                        Init($"if ({n}) sgl_anim_delete_by_obj({n});");
                    if(themed.Contains(w)&&HasStyle(w,"Pressed"))Init($"held_{n}=false;");
                    if(themed.Contains(w)&&w.Attribute("enabled")!=null)Init($"input_flags_{n}=0;");
                    if(Kind(w)=="Arc")Init($"track_{n}=NULL;");
                    Init($"{n}=NULL;");
                }
                Init($"if ({names[p]}) sgl_obj_delete({names[p]});");
                if(limit>0)Init($"ui_age[{i}]=0;");
                Init($"{names[p]}=NULL; break;");
            }
            Init("}");End();
            if(pages.Any(p=>Number(p,"peakBytes")>0)){
                Begin(Doc("核对建页可用内存","门槛包含用户预留量，不替代真实分配检查。仅释放已过回收安全点的缓存页，切换栈内不回收。","可尝试建页时为真","[in] bytes 建页门槛，字节"),"static bool ui_admit(size_t bytes)",false);
                if(limit>0){
                    Init("while (sgl_mm_get_monitor().free_size < bytes) {");
                    Init("    if (ui_collect_pending) return false;");
                    Init("    unsigned age=0, victim=0;");
                    Init($"    for(unsigned i=0;i<{pages.Count};++i) if(i!=ui_current && ui_age[i]>age) {{ age=ui_age[i]; victim=i; }}");
                    Init("    if (!age) return false;");
                    Init("    ui_drop(victim);");
                    Init("}");
                    Init("return true;");
                }else Init("return sgl_mm_get_monitor().free_size >= bytes;");
                End();
            }
            Begin(Doc("确保页面已创建","重建时从模型恢复变量，保持图表采样历史。","可加载时为真","[in] index 页面编号"),$"static bool ui_ensure({type} index)",false);
            Init("ui_page_failed=false;");
            Init("switch(index) {");
            for(int i=0;i<pages.Count;i++){
                long peak=Number(pages[i],"peakBytes");
                string gate=peak>0?$"!ui_admit({peak}u) || ":"";
                Init($"case {i}: if ({names[pages[i]]}) return true; ui_page_failed={gate}!ui_build_{Id(pages[i])}(); break;");
            }
            Init("default: return false; }");
            Init("if (ui_page_failed) { ui_drop(index); return false; }");
            if(dynamicWidgets.Length>0)Init("if (ui_ready) ui_refresh_dynamic(0);");
            Init("return true;");End();
            if(limit>0){
                Begin(Doc("更新最近使用顺序","仅记录离开的非常驻页，命中后移除旧排名。","无","[in] next 目标页"),$"static void ui_touch({type} next)",false);
                Init("unsigned hit=ui_age[next]; ui_age[next]=0;");
                Init($"if (hit) for(unsigned i=0;i<{pages.Count};++i) if(ui_age[i]>hit) --ui_age[i];");
                Init($"if (ui_current=={pages.Count}"+string.Concat(pages.Select((p,i)=>Resident(p)?$" || ui_current=={i}":""))+") return;");
                Init($"for(unsigned i=0;i<{pages.Count};++i) if(ui_age[i] && ui_age[i]<={limit}) ++ui_age[i];");
                Init("ui_age[ui_current]=1;");End();
            }
            Begin(Doc("回收离页对象","在下一次主循环执行，避免在输入回调栈内释放对象。"),"static void ui_collect(void)",false);
            Init("if (!ui_collect_pending || ui_transitioning) return;");
            Init("ui_collect_pending=false;");
            for(int i=0;i<pages.Count;i++)if(!Resident(pages[i]))
                Init($"if ({names[pages[i]]} && ui_current!={i}"+(limit>0?$" && ui_age[{i}]>{limit}":"")+$") ui_drop({i});");
            End();
        }
    }
}
