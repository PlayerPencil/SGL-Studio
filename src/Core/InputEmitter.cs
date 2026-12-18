using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        XElement[] KeyItems(XElement page) => widgets.Where(w=>w.Attribute("focusOrder")!=null &&
            w.Ancestors("Screen").First()==page).OrderBy(w=>Number(w,"focusOrder")).ToArray();

        void LoadKeys(XElement page)
        {
            var items=KeyItems(page);
            Init("if (ui_group->focused >= 0 && ui_group->obj[ui_group->focused]) {");
            Init("    sgl_obj_clear_focused(ui_group->obj[ui_group->focused]);");
            Init("    sgl_obj_set_dirty(ui_group->obj[ui_group->focused]);");
            Init("}");
            Init("ui_group->focused = -1;");
            Init("ui_group->editing = ui_group->pressed = 0;");
            Init($"ui_key_count = {items.Length};");
            for(int i=0;i<items.Length;i++)
                Init($"ui_key_items[{i}] = {names[items[i]]};");
            Init("for (int i=0; i<ui_group->count; ++i) ui_group->obj[i] = i<ui_key_count ? ui_key_items[i] : NULL;");
            Init("sgl_key_group_load(ui_group);");
        }

        void EmitInput(int count)
        {
            H("#define UI_HAS_KEYS 1");
            H("typedef enum { UI_KEY_UP=1, UI_KEY_DOWN, UI_KEY_LEFT, UI_KEY_RIGHT, UI_KEY_PRESS, UI_KEY_RELEASE, UI_KEY_BACK } ui_input_key_t;");
            C("static sgl_key_group_t *ui_group;");
            C($"static sgl_obj_t *ui_key_items[{count}];");
            C("static int ui_key_count;");
            BeforeThemeInput();
            Begin(Doc("传递旋钮和按键输入","每个定位格发送一次 LEFT 或 RIGHT。按键消抖后分别发送 PRESS 和 RELEASE。首次移动获取焦点，再次确认结束编辑，修改即时写回。","无","[in] key 已解码的方向、确认边沿或返回事件"),"void ui_input(ui_input_key_t key)");
            Init("if (!ui_ready) return;");
            if(Routed)Init("if (key == UI_KEY_BACK && !ui_group->pressed && !ui_group->editing && ui_history_depth()) { ui_back(); return; }");
            Init("if (!ui_key_count) return;");
            Init("for (int i=0; i<ui_key_count; ++i) {");
            Init("    sgl_obj_t *o = ui_key_items[i];");
            Init("    sgl_obj_t *p = o;");
            Init("    while (p && !sgl_obj_is_hidden(p)) { sgl_obj_t *parent = sgl_obj_get_parent(p); p = parent == p ? NULL : parent; }");
            Init("    if (!sgl_obj_is_clickable(o)) p=o;");
            Init("    if (p && ui_group->focused == i) {");
            Init("        sgl_obj_clear_focused(o);");
            Init("        ui_group->focused = -1;");
            Init("        ui_group->editing = ui_group->pressed = 0;");
            Init("    }");
            Init("    ui_group->obj[i] = p ? NULL : o;");
            Init("}");
            // A PRESSED action can change pages before SGL finishes setting pressed.
            Init("if (ui_group->focused < 0) ui_group->pressed = 0;");
            Init("if (ui_group->pressed && key != UI_KEY_RELEASE) return;");
            Init("if (ui_group->focused < 0) {");
            Init("    if (key != UI_KEY_BACK && key != UI_KEY_RELEASE) sgl_key_right();");
            Init("    return;");
            Init("}");
            var dropdowns=widgets.Where(w=>Kind(w)=="Dropdown"&&w.Attribute("focusOrder")!=null).Select(w=>"o == "+names[w]).ToArray();
            if(dropdowns.Length>0){
                Init("sgl_obj_t *o = ui_group->obj[ui_group->focused];");
                Init($"bool picker = {string.Join(" || ",dropdowns)};");
            }
            Init("switch (key) {");
            Init("case UI_KEY_UP: sgl_key_up(); break;");
            Init("case UI_KEY_DOWN: sgl_key_down(); break;");
            Init("case UI_KEY_LEFT: sgl_key_left(); break;");
            Init("case UI_KEY_RIGHT: sgl_key_right(); break;");
            Init("case UI_KEY_PRESS:");
            Init("case UI_KEY_BACK:");
            Init("    if (key == UI_KEY_BACK || ui_group->editing) {");
            if(dropdowns.Length>0)Init("        if (picker && ui_group->editing && ((sgl_dropdown_t *)o)->is_open) { sgl_key_enter_pressed(); sgl_key_enter_released(); if (ui_group->focused < 0) return; }");
            Init("        sgl_key_esc();");
            Init("    } else {");
            Init("        sgl_key_enter_pressed();");
            if(dropdowns.Length>0)Init("        if (picker && ui_group->editing && !((sgl_dropdown_t *)o)->is_open) { sgl_key_enter_pressed(); sgl_key_enter_released(); }");
            Init("    }");
            Init("    break;");
            Init("case UI_KEY_RELEASE: if (ui_group->pressed) sgl_key_enter_released(); break;");
            Init("default: break;");
            Init("}");
            End();
            AfterThemeInput();
        }
    }
}
