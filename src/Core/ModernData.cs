using System.Xml.Linq;
using System.Globalization;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        static bool IsModernData(XElement w) =>
            Kind(w) is "Gauge" or "Battery" or "Chart" && A(w, "variant") == "modern";

        void CreateModernData(XElement w)
        {
            var n = names[w];
            Init($"{n} = sgl_canvas_create({names[w.Parent!]});");
            Init($"if (!{n}) return;");
            Init($"sgl_obj_set_pos({n}, {Number(w, "x")}, {Number(w, "y")});");
            Init($"sgl_obj_set_size({n}, {Number(w, "width")}, {Number(w, "height")});");
            Init($"sgl_canvas_set_painter_cb({n}, paint_{n});");
            if (!Lazy && Kind(w) == "Chart" && Bind(w) == "" && Series(w).Length == 0 && w.Attribute("expr") == null)
                Update(w, Number(w, "value").ToString(CultureInfo.InvariantCulture));
        }

        void UpdateModernData(XElement w, string value)
        {
            string n = names[w];
            // Bound widgets read the existing typed model directly. Only a computed
            // expression needs storage between the refresh and the next paint.
            if (w.Attribute("expr") != null) Init($"ui_level_{n} = (int32_t)({value});");
            Init($"sgl_obj_set_dirty({n});");
        }

        void ModernDataBackground(XElement w, string value)
        {
            var n = names[w];
            Init($"ui_bg_{n} = {value};");
            Init($"sgl_obj_set_dirty({n});");
        }

        void EmitModernData()
        {
            var data = widgets.Where(IsModernData).ToArray();
            if (data.Length == 0) return;
            bool hasChart = data.Any(w => Kind(w) == "Chart");
            bool hasGauge = data.Any(w => Kind(w) == "Gauge");
            bool hasBattery = data.Any(w => Kind(w) == "Battery");
            if (hasGauge || hasBattery || data.Any(w => Flag(w, "axisLabels") == "true")) EmitDataText();
            if (hasGauge) EmitDataGauge();
            if (hasBattery) EmitDataBattery();
            if (hasChart) EmitDataChart(data);
            foreach (var w in data)
            {
                var n = names[w]; var kind = Kind(w);
                string bg = Rgb(w, "bg", "#0F1D30");
                if (Studio.Dynamic(w, "bg")) { C($"static sgl_color_t ui_bg_{n};"); bg = "ui_bg_" + n; }
                string level = Bind(w) != "" ? $"ui_get_{Bind(w)}()" : Number(w, "value").ToString(CultureInfo.InvariantCulture);
                if (kind != "Chart" && w.Attribute("expr") != null) { level = "ui_level_" + n; C($"static int32_t {level};"); }
                Begin(Doc($"绘制 {Id(w)}", "由 SGL 在分块刷新时调用，只写当前裁剪区，样式常量保存在只读区。", "无", "[in,out] surf 当前画面缓冲", "[in] area 有效裁剪区", "[in] obj 所属画布"),
                    $"static void paint_{n}(sgl_surf_t *surf, sgl_area_t *area, sgl_obj_t *obj)", false);
                Init($"sgl_draw_fill_rect(surf, area, &obj->coords, 0, {bg}, 255);");
                if (kind == "Chart") DataChartInstance(w);
                else
                {
                    long min = Number(w, "min"), max = Number(w, "max", 100);
                    Init($"int64_t raw = {level};");
                    Init($"if (raw < {min}LL) raw = {min}LL;");
                    Init($"if (raw > {max}LL) raw = {max}LL;");
                    if (kind == "Gauge") DataGaugeInstance(w);
                    else DataBatteryInstance(w);
                }
                End();
            }
        }

        void EmitDataText()
        {
            Begin(Doc("居中绘制数值", "使用 SGL 内置整数格式化，复用当前线程的栈空间。", "无",
                "[in,out] s 分块帧缓冲", "[in] a 裁剪范围", "[in] x 水平中心", "[in] y 垂直中心", "[in] number 显示数值", "[in] percent 是否附加百分号", "[in] font 字体", "[in] color 文字颜色"),
                "static void ui_data_text(sgl_surf_t *s, sgl_area_t *a, int x, int y, int32_t number, bool percent, const sgl_font_t *font, sgl_color_t color)", false);
            C("""
    char text[14];
    int h = sgl_font_get_height(font);
    if (y+h < s->y1 || y-h > s->y2) return;
    sgl_snprintf(text, sizeof(text), percent ? "%d%%" : "%d", (int)number);
    sgl_draw_string(s, a, x - sgl_font_get_string_width(text, font)/2, y - h/2, text, color, 255, font);
""");
            End();
        }

        void DataGaugeInstance(XElement w)
        {
            long start = Number(w, "startAngle", 135), sweep = Number(w, "sweep", 270);
            long min = Number(w, "min"), span = Number(w, "max", 100) - min;
            long ticks = w.Attribute("scaleAngle") != null ? sweep / Number(w, "scaleAngle") :
                w.Attribute("scaleStep") != null ? (span + Number(w, "scaleStep") - 1) / Number(w, "scaleStep") : 10;
            string color = Rgb(w, "color", "#2DD4BF");
            // Match the pinned engine's integer-degree Q15 sine table, including cardinal angles.
            int divs=(int)Math.Clamp(ticks,1,90);
            int divisions=divs<=16&&Math.Min(Number(w,"width"),Number(w,"height"))>=137?5:divs<=24?2:1;
            int count=divs*divisions;
            static int Sin(long degrees){
                long a=degrees%360;
                var quadrant=a%180;
                return (a>=180?-1:1)*(int)Math.Round(Math.Sin(Math.Min(quadrant,180-quadrant)*Math.PI/180)*32767);
            }
            Init("static const ui_dial_mark_t marks[] = {");
            for(int i=0;i<=count;i++){
                long deg=(i*sweep+count/2)/count,angle=start+90+deg;
                Init($"    {{ {Sin(angle)}, {-Sin(angle+90)}, {deg} }},");
            }
            Init("};");
            Init("static const ui_dial_t dial = {");
            Init($"    .marks=marks, .sub={divisions},");
            Init($"    .start={(start + 90) % 360}, .sweep={sweep}, .min={min}, .range={span}, .limit={Number(w, "warningValue", min + span + 1)},");
            Init($"    .divs={Math.Clamp(ticks, 1, 90)}, .every={Number(w, "textInterval", 2)}, .arc={Number(w, "arcWidth")}, .tick={Number(w, "scaleWidth", 1)},");
            Init($"    .len={Number(w, "scaleLength")}, .needle={Number(w, "pointerWidth", 3)}, .hub={Number(w, "hubRadius")},");
            Init($"    .active={color}, .pointer={Rgb(w, "pointerColor", "#EDF6FF")}, .scale={Rgb(w, "scaleColor", "#7893AD")},");
            Init($"    .center={Rgb(w, "hubColor", A(w, "color", "#2DD4BF"))}, .label={Rgb(w, "textColor", "#E2E8F0")}, .font=&{A(w, "font", "consolas14")}");
            Init("};");
            Init("ui_data_dial(surf, area, &obj->coords, &dial, (int)raw);");
        }

        void EmitDataGauge()
        {
            C("""
typedef struct { int16_t dx, dy, deg; } ui_dial_mark_t;
typedef struct {
    const ui_dial_mark_t *marks;
    uint8_t sub;
    int16_t min, range;
    int32_t limit;
    uint16_t start, sweep;
    uint8_t divs, every, arc, tick, len, needle, hub;
    sgl_color_t active, pointer, scale, center, label;
    const sgl_font_t *font;
} ui_dial_t;
""");
            Begin(Doc("绘制仪表圆弧", "统一先归一化角度，避免 9 位角度字段截断跨零圆弧。", "无", "[in,out] s 分块帧缓冲", "[in] a 裁剪范围", "[in,out] arc 圆弧参数", "[in] start 起始角", "[in] span 顺时针角度，0 至 360", "[in] color 圆弧颜色"),
                "static void ui_data_arc(sgl_surf_t *s, sgl_area_t *a, sgl_draw_arc_t *arc, int start, int span, sgl_color_t color)", false);
            C("""
    if (span <= 0) return;
    arc->start_angle = span == 360 ? 0 : start % 360;
    arc->end_angle = span == 360 ? 360 : (start + span) % 360;
    arc->color = color;
    if (span>=270) { sgl_draw_fill_arc(s,a,arc); return; }
    /* Bound the arc midline by its endpoints and any cardinal extrema.
       Pad for round caps, the antialias fringe and SGL's Q8 plane tests. */
    int r=(arc->radius_out+arc->radius_in)/2;
    int pad=arc->radius_out-r+3+(r>>7);
    int x0=r*sgl_sin(start)/SGL_SIN_FIXED_ONE, y0=-r*sgl_cos(start)/SGL_SIN_FIXED_ONE;
    int x1=r*sgl_sin(start+span)/SGL_SIN_FIXED_ONE, y1=-r*sgl_cos(start+span)/SGL_SIN_FIXED_ONE;
    int left=sgl_min(x0,x1), right=sgl_max(x0,x1), top=sgl_min(y0,y1), bottom=sgl_max(y0,y1);
    for(int q=start/90+1;q*90<start+span;++q){
        switch(q&3){ case 0: top=-r;break; case 1: right=r;break; case 2: bottom=r;break;default:left=-r;break; }
    }
    int cy=arc->cy,cx=arc->cx;
    if(cy+top-pad>s->y2 || cy+bottom+pad<s->y1 || cx+left-pad>s->x2 || cx+right+pad<s->x1)return;
    sgl_area_t bounds={.x1=sgl_max(a->x1,cx+left-pad), .x2=sgl_min(a->x2,cx+right+pad),
        .y1=sgl_max(a->y1,cy+top-pad), .y2=sgl_min(a->y2,cy+bottom+pad)};
    if(bounds.x1<=bounds.x2 && bounds.y1<=bounds.y2)sgl_draw_fill_arc(s,&bounds,arc);
""");
            End();
            Begin(Doc("绘制分段仪表", "使用 SGL 定点三角函数绘制进度、警戒区、刻度、指针及读数。", "无",
                "[in,out] s 分块帧缓冲", "[in] a 裁剪范围", "[in] rect 控件外框", "[in] d 只读仪表参数", "[in] value 已限幅读数"),
                "static void ui_data_dial(sgl_surf_t *s, sgl_area_t *a, const sgl_area_t *rect, const ui_dial_t *d, int value)", false);
            C("""
    int cx=(rect->x1+rect->x2)/2, cy=(rect->y1+rect->y2)/2;
    int r=sgl_min(rect->x2-rect->x1, rect->y2-rect->y1)/2-3;
    if (r < 8) return;
    int arc_w=sgl_min(d->arc ? d->arc : sgl_max(3,r/12), r/3);
    int outer=r-arc_w-4, tick_len=sgl_min(d->len ? d->len : sgl_max(3,r/11), r/4);
    int hub=sgl_min(d->hub ? d->hub : sgl_max(3,r/15), r/3);
    int active=((value-d->min)*d->sweep+d->range/2)/d->range;
    int warn=d->limit > d->min + d->range ? d->sweep : (d->limit-d->min)*d->sweep/d->range;
    sgl_color_t alarm=sgl_rgb(251,113,133);
    sgl_draw_arc_t arc={ .alpha=255, .mode=SGL_ARC_MODE_NORMAL_SMOOTH, .cx=cx, .cy=cy, .radius_in=r-arc_w, .radius_out=r };
    ui_data_arc(s,a,&arc,d->start,d->sweep,sgl_rgb(48,68,93));
    ui_data_arc(s,a,&arc,d->start+warn,d->sweep-warn,sgl_rgb(107,52,71));
    ui_data_arc(s,a,&arc,d->start,sgl_min(active,warn),d->active);
    ui_data_arc(s,a,&arc,d->start+warn,active-warn,alarm);
    if (r < 22) return;
    int minors=d->divs <= 16 && r>=65 ? 5 : (d->divs <= 24 ? 2 : 1);
    int count=d->divs*minors, font_h=sgl_font_get_height(d->font);
    int label_r=outer-tick_len-font_h;
    for (int i=0;i<=count;i++) {
        if (i==count && d->sweep==360) break;
        int deg,dx,dy;
        if(minors==d->sub){
            const ui_dial_mark_t *mark=d->marks+i;
            deg=mark->deg; dx=mark->dx; dy=mark->dy;
        }else{
            deg=(i*d->sweep + count/2)/count;
            dx=sgl_sin(d->start+deg); dy=-sgl_cos(d->start+deg);
        }
        bool major=(i%minors)==0;
        int inner=outer-(major ? tick_len : sgl_max(2,tick_len/2));
        int y1=cy+outer*dy/SGL_SIN_FIXED_ONE,y2=cy+inner*dy/SGL_SIN_FIXED_ONE;
        if(sgl_min(y1,y2)<=s->y2+7 && sgl_max(y1,y2)>=s->y1-7){
            sgl_color_t shade=deg>=warn && d->limit<=d->min+d->range ? alarm : (deg<=active ? d->active : d->scale);
            sgl_draw_line_t line={.x1=cx+outer*dx/SGL_SIN_FIXED_ONE, .y1=cy+outer*dy/SGL_SIN_FIXED_ONE,
                .x2=cx+inner*dx/SGL_SIN_FIXED_ONE, .y2=cy+inner*dy/SGL_SIN_FIXED_ONE,
                .width=sgl_min(major ? d->tick+1 : d->tick,6), .alpha=major ? 255 : 170, .color=shade};
            sgl_draw_line(s,a,&line);
        }
        if (major && label_r>font_h*2 && (i/minors)%d->every==0) {
            ui_data_text(s,a,cx+label_r*dx/SGL_SIN_FIXED_ONE,cy+label_r*dy/SGL_SIN_FIXED_ONE,
                d->min+(i*d->range+count/2)/count,false,d->font,d->label);
        }
    }
    int length=outer-tick_len-3;
    sgl_draw_line_t needle={.x1=cx, .y1=cy, .x2=cx+length*sgl_sin(d->start+active)/SGL_SIN_FIXED_ONE,
        .y2=cy-length*sgl_cos(d->start+active)/SGL_SIN_FIXED_ONE, .width=sgl_min(d->needle,hub),
        .alpha=255, .color=value>=d->limit ? alarm : d->pointer};
    sgl_draw_line(s,a,&needle);
    sgl_draw_fill_circle(s,a,cx,cy,hub+2,sgl_rgb(25,42,62),255);
    sgl_draw_fill_circle(s,a,cx,cy,hub,d->center,255);
    sgl_draw_fill_circle(s,a,cx,cy,sgl_max(1,hub/3),SGL_COLOR_WHITE,245);
    if (r>=font_h*3 && d->sweep<=320)
        ui_data_text(s,a,cx,cy+r*7/10,value,false,d->font,value>=d->limit ? alarm : d->label);
""");
            End();
        }
        void DataBatteryInstance(XElement w)
        {
            var range = Number(w, "max", 100) - Number(w, "min");
            Init("static const ui_cells_t cells = {");
            Init($"    .low={Rgb(w, "lowColor", "#FB7185")}, .mid={Rgb(w, "mediumColor", "#FBBF24")}, .high={Rgb(w, "highColor", A(w, "color", "#2DD4BF"))},");
            Init($"    .edge={Rgb(w, "borderColor", "#7893AD")}, .charge={Rgb(w, "chargingColor", "#FFFFFF")}, .label={Rgb(w, "textColor", "#E2E8F0")},");
            Init($"    .vertical={Flag(w, "vertical")}, .charging={Flag(w, "charging")}, .count={Number(w, "cells", 5)}, .font=&{A(w, "font", "consolas14")}");
            Init("};");
            Init($"ui_data_cells(surf, area, &obj->coords, &cells, ((int32_t)(raw-({Number(w, "min")}))*100+{range / 2})/{range});");
        }

        void EmitDataBattery()
        {
            C("""
typedef struct {
    sgl_color_t low, mid, high, edge, charge, label;
    uint8_t vertical, charging, count;
    const sgl_font_t *font;
} ui_cells_t;
""");
            Begin(Doc("绘制电池指示器", "按可用尺寸分配电芯、端子和读数，末段按电量比例裁剪。", "无",
                "[in,out] s 分块帧缓冲", "[in] a 裁剪范围", "[in] box 控件外框", "[in] cfg 样式参数", "[in] level 电量百分比，0 至 100"),
                "static void ui_data_cells(sgl_surf_t *s, sgl_area_t *a, const sgl_area_t *box, const ui_cells_t *cfg, int level)", false);
            C("""
    int x=box->x1+2, y=box->y1+2, w=box->x2-box->x1-3, h=box->y2-box->y1-3;
    int fh=sgl_font_get_height(cfg->font), fw=sgl_font_get_string_width("100%",cfg->font);
    bool vert=cfg->vertical;
    if (vert && h>fh+44 && w>=fw) {
        ui_data_text(s,a,x+w/2,y+h-fh/2,level,true,cfg->font,cfg->label);
        h-=fh+6;
    } else if (!vert && w>fw+58 && h>=fh) {
        ui_data_text(s,a,x+w-fw/2-2,y+h/2,level,true,cfg->font,cfg->label);
        w-=fw+12;
    }
    if (w<12 || h<12) return;
    int cap=sgl_max(2,sgl_min(w,h)/10);
    int cross;
    if (vert && w>h*2/3) { x+=(w-h*2/3)/2; w=h*2/3; }
    if (!vert && h>w*2/3) { y+=(h-w*2/3)/2; h=w*2/3; }
    cross=vert ? w : h;
    int corner=sgl_max(2,cross/5);
    sgl_area_t tip;
    if (vert) {
        tip=(sgl_area_t){.x1=x+w/3,.x2=x+w-1-w/3,.y1=y,.y2=y+cap};
        y+=cap+2; h-=cap+2;
    } else {
        tip=(sgl_area_t){.x1=x+w-cap-1,.x2=x+w-1,.y1=y+h/3,.y2=y+h-1-h/3};
        w-=cap+2;
    }
    if(w<8 || h<8) return;
    sgl_draw_fill_rect(s,a,&tip,cap/2,cfg->edge,230);
    sgl_area_t shell={.x1=x,.y1=y,.x2=x+w-1,.y2=y+h-1};
    sgl_draw_fill_rect_border(s,a,&shell,corner,cfg->edge,cross>=22?2:1,255);
    int pad=sgl_max(2,sgl_min(6,cross/8));
    x+=pad; y+=pad; w-=2*pad; h-=2*pad;
    if (w<=0 || h<=0) return;
    int run=vert ? h : w, gap=cross>=24 ? 2 : 1;
    int count=sgl_max(1,sgl_min((int)cfg->count,run/(gap+2)));
    int free_len=run-(count-1)*gap;
    sgl_color_t ink=level<=20 ? cfg->low : level<=50 ? cfg->mid : cfg->high;
    for(int i=0;i<count;i++) {
        int pos=i*free_len/count+i*gap, size=(i+1)*free_len/count-i*free_len/count;
        int lit=sgl_min(100,sgl_max(0,level*count-100*i));
        int length=(lit*size+50)/100;
        sgl_area_t cell={.x1=x,.x2=x+w-1,.y1=y,.y2=y+h-1};
        if(vert){cell.y2-=pos;cell.y1=cell.y2-size+1;}
        else{cell.x1+=pos;cell.x2=cell.x1+size-1;}
        int radius=sgl_min(3,sgl_min(size,sgl_min(w,h))/3);
        sgl_draw_fill_rect(s,a,&cell,radius,sgl_rgb(48,68,93),255);
        if(length<=0)continue;
        if(vert)cell.y1=cell.y2-length+1;else cell.x2=cell.x1+length-1;
        sgl_draw_fill_rect(s,a,&cell,sgl_min(radius,length/2),ink,255);
    }
    if (cfg->charging && w>=14 && h>=14) {
        int cx=x+w/2,cy=y+h/2,dy=sgl_min(w,h)/2-1,dx=dy/2;
        sgl_draw_line_t bolt={.color=cfg->charge,.width=sgl_max(2,dy/4),.alpha=255,
            .x1=cx+dx/2,.y1=cy-dy,.x2=cx-dx,.y2=cy};
        sgl_draw_line(s,a,&bolt);
        bolt.x1=cx-dx;bolt.y1=cy;bolt.x2=cx+dx;sgl_draw_line(s,a,&bolt);
        bolt.x1=cx+dx;bolt.x2=cx-dx/2;bolt.y2=cy+dy;sgl_draw_line(s,a,&bolt);
    }
""");
            End();
        }

        void EmitFeed(XElement w)
        {
            string n=names[w],feed=A(w,"feed");
            long count=Number(w,"points",60), min=Number(w,"min"), max=Number(w,"max",100);
            Begin(Doc("追加独立图表采样","每次调用均保存一个样本，包括重复值。单独管理采集和刷新频率，不修改变量。","无","[in] point 样本，按图表范围限幅","[in] publish 当前样本后请求重绘"),$"void ui_feed_{feed}(int32_t point, bool publish)");
            Init($"if (point<{min}) point={min};");
            Init($"if (point>{max}) point={max};");
            Init($"samples_{n}[head_{n}]=({SampleType(w)})point;");
            Init($"head_{n}=head_{n}=={count-1}?0:head_{n}+1;");
            Init($"if (publish && {n}) sgl_obj_set_dirty({n});");
            End();
        }

        void DataChartInstance(XElement w)
        {
            var n = names[w];
            int count = (int)Number(w, "points", 60);
            var min = Number(w, "min"); var span = Number(w, "max", 100) - min;
            bool labels = Flag(w, "axisLabels") == "true";
            var mode = A(w, "plotMode");
            Init("static const ui_plot_t plot = {");
            Init($"    .min={min}LL, .span={span}LL, .count={count}, .lw={Math.Clamp(Number(w, "lineWidth", 2), 1, 32)},");
            Init($"    .grid={Rgb(w, "gridColor", "#30445D")}, .grid_a={(Flag(w, "grid", true) == "true" ? Number(w, "gridAlpha", 180) : 0)}, .dashed={Flag(w, "gridDashed")},");
            Init($"    .axes={Rgb(w, "axisColor", "#A7BFD8")}, .font={(labels ? "&" + A(w, "font", "consolas14") : "NULL")}, .ticks={Flag(w, "axisTicks")},");
            Init($"    .xs={Number(w, "xStep")}, .ys={Number(w, "yStep")}, .fill={(Flag(w, "fill", true) == "true" && mode != "points" ? Number(w, "fillAlpha", 100) : 0)},");
            Init($"    .points={(mode is "both" or "points" ? Number(w, "pointSize", 3) : 0)}, .square={(A(w, "pointShape") == "square" ? 1 : 0)}, .line={(mode == "points" ? 0 : 1)}");
            Init("};");
            Init("sgl_area_t bounds = obj->coords;");
            if (w.Attribute("borderColor") != null) Init($"sgl_draw_fill_rect_border(surf,area,&bounds,3,{Rgb(w, "borderColor", "#30445D")},1,255);");
            Init("if (!ui_data_axes(surf,area,&bounds,&plot)) return;");
            string[] defaults = ["#60A5FA", "#FFB460", "#EF476F", "#C084FC", "#ACC654", "#EF7498", "#FDE047"];
            var colors = A(w, "seriesColors").Split(',', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i <= Series(w).Length; i++)
            {
                string color = Rgb(w, "color", "#2DD4BF");
                if (i > 0)
                {
                    var b = Convert.FromHexString((colors.ElementAtOrDefault(i - 1) ?? defaults[i - 1])[1..]);
                    color = $"sgl_rgb({b[0]},{b[1]},{b[2]})";
                }
                Init($"ui_data_curve(surf,area,&bounds,&plot,samples_{n}{(i == 0 ? "" : "_" + i)},head_{n},{color});");
            }
        }

        void EmitDataChart(XElement[] data)
        {
            bool labels = data.Any(w => Kind(w) == "Chart" && Flag(w, "axisLabels") == "true");
            C("""
typedef struct {
    int32_t min;
    uint32_t span;
    uint16_t count, xs, ys;
    uint8_t lw, fill, points, square, line, grid_a, ticks, dashed;
    sgl_color_t grid, axes;
    const sgl_font_t *font;
} ui_plot_t;
""");
            Begin(Doc("计算绘图区并绘制网格", "优先采用指定轴步长，限制过密标签，按可用尺寸预留坐标边距。", "有有效绘图区返回 true",
                "[in,out] s 分块帧缓冲", "[in] a 裁剪范围", "[in,out] b 控件矩形，返回绘图范围", "[in] p 绘制选项"),
                "static bool ui_data_axes(sgl_surf_t *s, sgl_area_t *a, sgl_area_t *b, const ui_plot_t *p)", false);
            C("""
    b->x1+=8; b->x2-=8; b->y1+=8; b->y2-=8;
    if (p->font) { b->x1+=30; b->x2-=5; b->y1+=3; b->y2-=sgl_font_get_height(p->font)+5; }
    int w=b->x2-b->x1, h=b->y2-b->y1;
    if(w<=0 || h<=0 || !p->span) return false;
    if(!p->grid_a && !p->font && !p->ticks) return true;
    for(int axis=0;axis<2;axis++){
        uint32_t range=axis ? p->span : (uint32_t)p->count-1;
        uint32_t step=axis ? p->ys : p->xs;
        int length=axis?h:w;
        int divs=axis ? 4 : 6;
        if(step && range/step <= 64)divs=(int)(range/step);
        else {step=0;divs=sgl_min(divs,(int)sgl_min(range,6u));}
        for(int i=0;i<=divs;i++){
            uint32_t v=step ? step*i : (uint32_t)((uint64_t)range*i/divs);
            int shift=step ? (int)((uint64_t)length*v/range) : length*i/divs;
            int x=b->x1+(axis?0:shift), y=b->y2-(axis?shift:0);
            if(p->grid_a){
                int len=axis?w:h, stride=p->dashed?7:len+1;
                for(int j=0;j<=len;j+=stride){
                    int to=p->dashed?sgl_min(len,j+3):len;
                    if(axis)sgl_draw_fill_hline(s,a,y,x+j,x+to,1,p->grid,p->grid_a);
                    else sgl_draw_fill_vline(s,a,x,y-to,y-j,1,p->grid,p->grid_a);
                }
            }
            if(p->ticks){
                if(axis)sgl_draw_fill_hline(s,a,y,x-3,x,1,p->axes,255);
                else sgl_draw_fill_vline(s,a,x,y,y+3,1,p->axes,255);
            }
""");
            if (labels) C("""
            if(p->font && (i==0 || length>=divs*(axis?sgl_font_get_height(p->font):24) || i==divs))
                ui_data_text(s,a,axis?x-20:x,axis?y:y+5+sgl_font_get_height(p->font)/2,
                    (int32_t)((axis?(int64_t)p->min:0)+v),false,p->font,p->axes);
""");
            C("        }\n    }\n    return true;");
            End();
            Begin(Doc("计算单调插值切线", "两侧斜率异号时置零，避免曲线超过样本极值。", "斜率，单位为像素", "[in] a 左侧斜率", "[in] b 右侧斜率"),
                "static int ui_data_slope(int a, int b)", false);
            Init("return a>0 && b>0 ? sgl_min(a,b) : (a<0 && b<0 ? sgl_max(a,b) : 0);");
            End();
            Begin(Doc("读取采样列极值","按时间顺序访问环形缓冲，列区间左闭右开。","无","[in] data 环形样本","[in] count 环长","[in] head 最早样本","[in] first 起始序号","[in] end 结束序号","[out] low 最小值","[out] high 最大值"),$"static void ui_plot_extrema(const {ModernSampleType} *data, unsigned count, unsigned head, unsigned first, unsigned end, int *low, int *high)",false);
            Init("unsigned at=head+first; if(at>=count) at-=count;");
            Init("int lo=data[at],hi=lo;");
            Init("while (++first<end) { if (++at==count) at=0; int v=data[at]; if (v<lo) lo=v; if (v>hi) hi=v; }");
            Init("*low=lo; *high=hi;");End();
            Begin(Doc("绘制单条采样曲线", "逐列进行 Q8 三次插值和抗锯齿混色。直接写当前分块，不申请整屏像素或工作数组。", "无",
                "[in,out] s 分块帧缓冲", "[in] a 裁剪范围", "[in] b 曲线区域", "[in] p 绘制选项", "[in] samples 已限幅的采样序列", "[in] head 环形缓冲最早样本位置", "[in] ink 线条颜色"),
                $"static void ui_data_curve(sgl_surf_t *s, sgl_area_t *a, const sgl_area_t *b, const ui_plot_t *p, const {ModernSampleType} *samples, unsigned head, sgl_color_t ink)", false);
            C("""
    sgl_area_t clip;
    if (!sgl_surf_clip(s,a,&clip)) return;
    int w=b->x2-b->x1, h=b->y2-b->y1, last=p->count-1;
    int inset=sgl_max(6,sgl_max(p->points+3,p->lw/2));
    int top=sgl_max(clip.y1,b->y1-inset), bottom=sgl_min(clip.y2,b->y2+inset);
    if(top>bottom || clip.x1>b->x2+16 || clip.x2<b->x1-16) return;
    if(p->line && !p->points && p->count>w+1){
        int columns=w+1, prev=0;
        for(int i=0;i<columns;i++){
            int low,high;
            ui_plot_extrema(samples,p->count,head,i*p->count/columns,(i+1)*p->count/columns,&low,&high);
            int y0=b->y2-(high-p->min)*h/(int)p->span;
            int y1=b->y2-(low-p->min)*h/(int)p->span;
            int x=b->x1+i;
            if(p->fill && y1<b->y2) sgl_draw_fill_vline(s,a,x,y1+1,b->y2,1,ink,p->fill);
            int mid=(y0+y1)/2;
            if(i){y0=sgl_min(y0,prev);y1=sgl_max(y1,prev);}
            if(y1>=top && y0<=bottom)sgl_draw_fill_vline(s,a,x,y0,y1,p->lw,ink,255);
            prev=mid;
        }
        return;
    }
    unsigned pos=head;
    int fade=((int)p->fill<<16)/h, previous=0, y=0, next=0, following=0, prevq=0;
    for(int i=0;i<=last;i++){
        int x=b->x1+i*w/last;
        if(!i){
            y=previous=b->y2-(int)(((int64_t)samples[pos]-p->min)*h/p->span);
            next=b->y2-(int)(((int64_t)samples[pos+1==p->count?0:pos+1]-p->min)*h/p->span);
            prevq=y*256;
        }
        unsigned ahead=pos+2; if(ahead>=p->count)ahead-=p->count;
        if(++pos==p->count)pos=0;
        if(i<last && p->line){
            int right=b->x1+(i+1)*w/last;
            int beyond=i+2<=last?b->y2-(int)(((int64_t)samples[ahead]-p->min)*h/p->span):next;
            int delta=next-y;
            int m0=i?ui_data_slope(y-previous,delta):delta;
            int m1=i+1<last?ui_data_slope(delta,beyond-next):delta;
            int len=sgl_max(1,right-x);
            for(int j=(i==0?0:1);j<=len;j++){
                int t=j*256/len, t2=t*t/256, t3=t*t2/256;
                int q=y*256+m0*t+(3*delta-2*m0-m1)*t2+(m0+m1-2*delta)*t3;
                int px=sgl_min(x+j,right);
                int edge=128*p->lw;
                int lo=sgl_min(prevq,q)-edge, hi=sgl_max(prevq,q)+edge;
                prevq=q;
                if(px<clip.x1 || px>clip.x2)continue;
                int start=sgl_max(top,lo/256-1);
                int end=sgl_min(bottom,p->fill?sgl_max(b->y2,hi/256+1):hi/256+1);
                if(start>end)continue;
                sgl_color_t *dot=sgl_surf_get_buf(s,px-s->x1,start-s->y1);
                for(int py=start;py<=end;py++){
                    int coverage=sgl_min(hi,py*256+128)-sgl_max(lo,py*256-128);
                    int alpha=(py*256>=q && py<b->y2)?sgl_min((int)p->fill,(b->y2-py)*fade>>16):0;
                    alpha=sgl_max(alpha,coverage);
                    if(alpha>0)*dot=alpha>=255?ink:sgl_color_mixer(ink,*dot,(uint8_t)alpha);
                    if(py<end)dot+=s->w;
                }
            }
            following=beyond;
        }
        if(p->points && p->square){
            int r=p->points;
            sgl_area_t mark={.x1=x-r,.x2=x+r,.y1=y-r,.y2=y+r};
            sgl_draw_fill_rect(s,a,&mark,1,ink,255);
        }else if(p->points || i==last){
            int r=p->points?p->points:3;
            if(i==last)sgl_draw_fill_circle(s,a,x,y,r+3,ink,65);
            sgl_draw_fill_circle(s,a,x,y,r,ink,255);
            if(i==last)sgl_draw_fill_circle(s,a,x,y,1,SGL_COLOR_WHITE,255);
        }
        previous=y; y=next;
        if(i+2<=last)next=p->line?following:b->y2-(int)(((int64_t)samples[ahead]-p->min)*h/p->span);
    }
""");
            End();
        }
    }
}
