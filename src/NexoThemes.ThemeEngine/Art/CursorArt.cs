using System.Text;
using NexoThemes.Core.Common;
using NexoThemes.Core.Models;
using static NexoThemes.ThemeEngine.Art.Svg;

namespace NexoThemes.ThemeEngine.Art;

/// <summary>Cursores de cada tema. Caixa de 256; o ponto ativo é dado em fração da largura.</summary>
public static class CursorArt
{
    public const int AnimationFrames = 16;
    public static bool IsAnimated(string role) => role is "Wait" or "AppStarting";

    public static (double X, double Y) HotSpot(string role) => role switch
    {
        "Arrow" or "Help" or "AppStarting" or "Pin" or "Person" => (0.055, 0.045),
        "Hand" => (0.40, 0.06),
        "NWPen" => (0.07, 0.93),
        "UpArrow" => (0.5, 0.06),
        _ => (0.5, 0.5),
    };

    public static string Draw(string role, string style, ThemePalette p, int frame = 0)
    {
        // Preenchimento e contorno sempre opostos em luminosidade: o ponteiro aparece sobre qualquer fundo.
        Rgb fill, line;
        switch (style)
        {
            case "minimal": (fill, line) = (new(255, 255, 255), new(40, 44, 52)); break;
            case "retro": (fill, line) = (Rgb.Parse("#FFF4D6"), Rgb.Parse("#2B2118")); break;
            case "pastel": (fill, line) = (p.Primary.Lighten(0.35), p.Accent.Darken(0.35)); break;
            case "crystal": (fill, line) = (new(255, 255, 255), p.Accent.Darken(0.15)); break;
            case "neon": (fill, line) = (p.Secondary.Darken(0.3), p.Primary); break;
            case "cyber": (fill, line) = (p.Primary, p.Accent); break;
            default: (fill, line) = (p.Primary.Luminance > 0.35 ? p.Primary.Darken(0.55) : p.Primary, new(255, 255, 255)); break;
        }
        var accent = p.Accent.ContrastWith(fill) >= 2 ? p.Accent : line;
        var corner = style switch { "cyber" or "carbon" => Corner.Chamfer, "retro" => Corner.Pixel, _ => Corner.Round };
        var r = style switch { "pastel" or "aurora" or "neon" => 16, "retro" => 0, "carbon" or "cyber" => 5, _ => 8 };
        string f = fill.ToHex(), l = line.ToHex(), a = accent.ToHex();
        const double w = 13;
        var sb = new StringBuilder();

        void Shape(string d) => sb.Append(Path(d, f, l, w));
        // Linhas: contorno largo por baixo, miolo por cima.
        void Line(string d, double t = 16) => sb.Append(Path(d, "none", l, t + w * 1.5)).Append(Path(d, "none", f, t));

        string Arrow() => style == "retro"
            ? "M14 12V180L56 140 82 198 112 184 86 128H142Z"
            : Poly(corner, (14, 12, r * 0.5), (152, 142, r), (92, 146, r * 0.6), (56, 196, r));

        switch (role)
        {
            case "Arrow": Shape(Arrow()); break;
            case "Help":
                Shape(Arrow());
                Line("M170 78c0-34 56-34 56 0 0 24-28 22-28 48", 15);
                sb.Append($"<circle cx=\"198\" cy=\"166\" r=\"15\" fill=\"{f}\" stroke=\"{l}\" stroke-width=\"9\"/>");
                break;
            case "AppStarting":
                Shape(Arrow());
                Spinner(sb, 188, 188, 44, 17, f, l, a, frame);
                break;
            case "Wait": Spinner(sb, 128, 128, 88, 28, f, l, a, frame); break;
            case "Crosshair": Line("M128 20V108M128 148V236M20 128H108M148 128H236", 9); break;
            case "IBeam": Line("M92 30c20 0 36 6 36 22 0-16 16-22 36-22M92 226c20 0 36-6 36-22 0 16 16 22 36 22M128 52V204", 10); break;
            case "NWPen":
                Shape(Poly(corner, (18, 238, 3), (38, 172, 4), (178, 32, r), (224, 78, r), (84, 218, 4)));
                sb.Append(Path("M150 60 196 106", "none", l, 9)).Append(Path("M18 238 28 206 50 228Z", a));
                break;
            case "No":
                sb.Append($"<circle cx=\"128\" cy=\"128\" r=\"82\" fill=\"none\" stroke=\"{l}\" stroke-width=\"46\"/><path d=\"M72 72 184 184\" stroke=\"{l}\" stroke-width=\"46\"/>");
                sb.Append($"<circle cx=\"128\" cy=\"128\" r=\"82\" fill=\"none\" stroke=\"{f}\" stroke-width=\"26\"/><path d=\"M72 72 184 184\" stroke=\"{f}\" stroke-width=\"26\"/>");
                break;
            case "SizeNS": Shape(Double(corner, r)); break;
            case "SizeWE": sb.Append("<g transform=\"rotate(90 128 128)\">"); Shape(Double(corner, r)); sb.Append("</g>"); break;
            case "SizeNWSE": sb.Append("<g transform=\"rotate(-45 128 128)\">"); Shape(Double(corner, r)); sb.Append("</g>"); break;
            case "SizeNESW": sb.Append("<g transform=\"rotate(45 128 128)\">"); Shape(Double(corner, r)); sb.Append("</g>"); break;
            case "SizeAll":
            {
                var pts = new List<(double, double, double)>();
                foreach (var angle in new[] { 0, 90, 180, 270 })
                    foreach (var (x, y, cr) in new (double, double, double)[] { (117, 117, 0), (117, 62, 0), (96, 62, r * 0.6), (128, 20, r * 0.6), (160, 62, r * 0.6), (139, 62, 0) })
                    {
                        var (dx, dy) = (x - 128, y - 128);
                        var (rx, ry) = angle switch { 0 => (dx, dy), 90 => (-dy, dx), 180 => (-dx, -dy), _ => (dy, -dx) };
                        pts.Add((128 + rx, 128 + ry, cr));
                    }
                Shape(Poly(Corner.Round, [.. pts]));
                break;
            }
            case "UpArrow": Shape(Poly(corner, (128, 14, r * 0.6), (196, 100, r), (148, 100, 0), (148, 236, r * 0.6), (108, 236, r * 0.6), (108, 100, 0), (60, 100, r))); break;
            case "Hand":
                Shape("M84 34c0-24 36-24 36 0V108c4-16 34-14 34 4 6-14 32-12 34 6 8-12 32-8 32 14V170c0 44-26 70-66 70-34 0-50-16-64-42L40 146c-12-20 14-36 28-18l16 22Z");
                sb.Append(Path("M120 108v34M154 114v30M188 122v26", "none", l, 8));
                break;
            case "Pin":
                Shape(Arrow());
                sb.Append(Path("M192 236C158 196 150 182 150 162a42 42 0 0 1 84 0c0 20-8 34-42 74Z", a, l, 9)).Append($"<circle cx=\"192\" cy=\"162\" r=\"14\" fill=\"{l}\"/>");
                break;
            case "Person":
                Shape(Arrow());
                sb.Append(Path("M192 112a27 27 0 1 0 .1 0ZM142 236c0-42 22-60 50-60s50 18 50 60Z", a, l, 9));
                break;
        }
        return Document("", sb.ToString());
    }

    static string Double(Corner corner, double r) => Poly(corner,
        (128, 16, r * 0.6), (180, 76, r), (143, 76, 0), (143, 180, 0), (180, 180, r), (128, 240, r * 0.6), (76, 180, r), (113, 180, 0), (113, 76, 0), (76, 76, r));

    static void Spinner(StringBuilder sb, double cx, double cy, double radius, double w, string f, string l, string a, int frame)
    {
        sb.Append($"<circle cx=\"{N(cx)}\" cy=\"{N(cy)}\" r=\"{N(radius)}\" fill=\"none\" stroke=\"{l}\" stroke-width=\"{N(w * 1.6)}\"/>");
        sb.Append($"<circle cx=\"{N(cx)}\" cy=\"{N(cy)}\" r=\"{N(radius)}\" fill=\"none\" stroke=\"{f}\" stroke-width=\"{N(w)}\"/>");
        double start = frame * 2 * Math.PI / AnimationFrames, end = start + Math.PI * 0.75;
        sb.Append(Path($"M{N(cx + radius * Math.Cos(start))} {N(cy + radius * Math.Sin(start))}A{N(radius)} {N(radius)} 0 0 1 {N(cx + radius * Math.Cos(end))} {N(cy + radius * Math.Sin(end))}", "none", a, w));
    }
}
