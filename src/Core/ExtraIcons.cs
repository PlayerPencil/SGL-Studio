using System.Xml.Linq;

namespace SglStudio;

public static partial class Generator
{
    private sealed partial class Emitter
    {
        readonly HashSet<string> declaredIcons = new(StringComparer.Ordinal);

        static int IconColor(XElement w)
        {
            var rgb = Convert.FromHexString(A(w, "color", "#FFFFFF")[1..]);
            return (rgb[0] >> 3) << 11 | (rgb[1] >> 2) << 5 | rgb[2] >> 3;
        }

        static string IconId(XElement w) => $"ui_icon_{A(w, "glyph", "diamond")}_{IconColor(w):x4}";

        // SGL reads a 16-bit little-endian color followed by one alpha byte per pixel.
        // Its icon->color field is not consulted by sgl_draw_icon. Share the bitmap
        // and descriptor across all instances with the same glyph and RGB565 color.
        void DeclareIcon(XElement w)
        {
            string id = IconId(w);
            if (!declaredIcons.Add(id)) return;
            string glyph = A(w, "glyph", "diamond");
            int color = IconColor(w);
            C($"static const uint8_t {id}_data[16 * 16 * 3] = {{");
            for (int y = 0; y < 16; y++)
            {
                var row = new List<string>();
                for (int x = 0; x < 16; x++)
                {
                    bool visible = glyph switch
                    {
                        "check" => x is >= 1 and <= 6 && Math.Abs(y - x - 6) <= 1 || x is >= 5 and <= 14 && Math.Abs(y + x - 17) <= 1,
                        "play" => x is >= 3 and <= 13 && Math.Abs(2 * y - 15) * 5 <= (14 - x) * 6,
                        "pause" => y is >= 2 and <= 13 && x is (>= 3 and <= 6) or (>= 9 and <= 12),
                        "back" => x is >= 2 and <= 9 && Math.Abs(Math.Abs(2 * y - 15) - (2 * x - 4)) <= 2 || x is >= 3 and <= 14 && y is 7 or 8,
                        "home" => Math.Abs(2 * x - 15) <= 2 * y - 1 && y <= 8 || x is >= 3 and <= 12 && y is >= 8 and <= 14 && !(x is >= 7 and <= 8 && y >= 11),
                        _ => Math.Abs(x - 7) + Math.Abs(y - 7) <= 7
                    };
                    row.Add(visible ? $"{color & 255},{color >> 8},255" : "0,0,0");
                }
                C("    " + string.Join(", ", row) + ",");
            }
            C("};");
            C($"static const sgl_icon_pixmap_t {id} = {{ .width=16, .height=16, .bitmap={id}_data }};");
        }
    }
}
