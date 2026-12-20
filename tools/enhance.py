"""Create an opt-in engine copy without changing the pinned checkout."""
from pathlib import Path
import argparse, shutil

parser = argparse.ArgumentParser()
parser.add_argument("destination", type=Path)
parser.add_argument("--queue", action="store_true", help="active page leaf fast path")
parser.add_argument("--merge-cost", type=int, default=0, help="transaction overhead in equivalent pixels")
parser.add_argument("--ambient-ms", type=int, default=0, help="Charge/Spinner redraw interval; Menu transitions capped at a 40 ms interval")
args = parser.parse_args()
if not 0 <= args.ambient_ms <= 500 or not 0 <= args.merge_cost <= 65535:
    parser.error("ambient period or transfer cost outside supported range")
src = Path(__file__).resolve().parents[1]/"third_party/sgl"
out = args.destination.resolve()
if out.exists() or src in out.parents:
    parser.error("choose a new directory outside the vendor tree")
out.mkdir(parents=True)
for item in ("source", "cmake"):
    shutil.copytree(src/item,out/item)
shutil.copyfile(src/"LICENSE",out/"LICENSE")
core = out/"source/core/sgl_core.c"

def edit(file, before, after):
    text = file.read_text(encoding="utf8")
    if text.count(before) != 1:
        raise RuntimeError(f"{file}: incompatible engine at {before!r}")
    file.write_text(text.replace(before,after),encoding="utf8")

if args.merge_cost:
    edit(core,"return sum > (int32_t)(mw * mh);",f"return sum + {args.merge_cost} > (int32_t)(mw * mh);")
if args.queue:
    edit(out/"source/include/sgl_core.h", "    obj->hide = 0;\n    sgl_dirty_area_push(&obj->area);", "    obj->hide = 0;\n    sgl_obj_set_dirty(obj);\n    sgl_dirty_area_push(&obj->area);")
    # Only immediate leaf children qualify. Structural updates invalidate borrowed pointers.
    anchor = 'void sgl_obj_remove(sgl_obj_t *obj)'
    marker = '/**\n * @brief remove an object from its parent'
    edit(core,marker,'''static sgl_obj_t *studio_pending[16];
static unsigned studio_count, studio_scan = 1;

'''+marker)
    for fn in [anchor, "void sgl_obj_free(sgl_obj_t *obj)", "void sgl_obj_set_destroyed(sgl_obj_t *obj)"]:
        edit(core,fn+"\n{",fn+"\n{\n    studio_scan = 1; studio_count = 0;")
    edit(core,"    sgl_free(obj);\n}", "    studio_scan = 1; studio_count = 0;\n    sgl_free(obj);\n}")
    edit(core,"    obj->dirty = 1;\n    sgl_system.fbdev.update_flag = 1;",'''    if (!studio_scan) {
        if (obj->parent != sgl_system.fbdev.active || obj->child || obj->destroyed || obj == sgl_system.fbdev.active) {
            studio_scan = 1;
        } else {
            unsigned i = 0;
            while (i < studio_count && studio_pending[i] != obj) ++i;
            if (i == 16) studio_scan = 1;
            else if (i == studio_count) studio_pending[studio_count++] = obj;
        }
    }
    obj->dirty = 1;
    sgl_system.fbdev.update_flag = 1;''')
    edit(core,"        sgl_dirty_area_harvest(sgl_system.fbdev.active);",'''        if (studio_scan || !studio_count) {
            sgl_dirty_area_harvest(sgl_system.fbdev.active);
        } else {
            for (unsigned i=0; i<studio_count; ++i) {
                sgl_obj_t *leaf=studio_pending[i];
                if (sgl_obj_is_hidden(leaf) || !sgl_obj_is_dirty(leaf)) continue;
                sgl_dirty_area_push(&leaf->area);
                sgl_area_t fill=sgl_obj_get_fill_rect(leaf->parent);
                if (sgl_area_clip(&fill,&leaf->coords,&leaf->area)) sgl_dirty_area_push(&leaf->area);
                else sgl_area_init(&leaf->area);
                sgl_obj_clear_dirty(leaf);
            }
        }
        studio_scan = studio_count = 0;''')
if args.ambient_ms:
    # Only limit intermediate offsets. The native slide entry and finish callbacks
    # remain unconditional, preserving the first/last frame and stack operations.
    menu = out/"source/widgets/menu/sgl_menu"
    edit(menu.with_suffix(".h"), "int16_t          slide_ofs;",
         "uint32_t         studio_slide_ms;\n    int16_t          slide_ofs;")
    edit(menu.with_suffix(".c"), "menu->slide_ofs = start_value;",
         "menu->studio_slide_ms = sgl_tick_get();\n    menu->slide_ofs = start_value;")
    edit(menu.with_suffix(".c"), "menu->slide_ofs = (int16_t)value;", f"""uint32_t now = sgl_tick_get();
    if ((uint32_t)(now - menu->studio_slide_ms) < {min(args.ambient_ms,40)}u) return;
    menu->studio_slide_ms = now;
    menu->slide_ofs = (int16_t)value;""")
    for name, ref, member, call in [
        ("charge","ch","uint16_t                  phase;","ch->phase = (uint16_t)(value & 0xFFFF);"),
        ("spinner","spinner","int16_t         angle;","sgl_spinner_set_angle(obj, (int16_t)value);")]:
        base = out/f"source/widgets/{name}/sgl_{name}"
        edit(base.with_suffix(".h"),member,member+"\n    uint32_t studio_last_ms;")
        init=f"sgl_obj_init(&{ref}->obj, parent);"
        edit(base.with_suffix(".c"),init,init+f"\n    {ref}->studio_last_ms = sgl_tick_get() - {args.ambient_ms}u;")
        prefix = "sgl_spinner_t *spinner = sgl_container_of(obj, sgl_spinner_t, obj);\n        " if name=="spinner" else ""
        # The original Charge updates disp_level during drawing. Never throttle
        # these catch-up frames, only the decorative wave at the target level.
        settled = "ch->disp_level == ch->level && " if name=="charge" else ""
        edit(base.with_suffix(".c"),call,prefix+f"""if ({settled}(uint32_t)(sgl_tick_get() - {ref}->studio_last_ms) < {args.ambient_ms}u) return;
        {ref}->studio_last_ms = sgl_tick_get();
        {call}""")
