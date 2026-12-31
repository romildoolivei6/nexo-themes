using System.Globalization;
using System.Text;

namespace NexoThemes.ThemeEngine.Art;

public enum Corner { Round, Chamfer, Pixel }

/// <summary>Pequenas peças para montar SVG sempre com ponto decimal.</summary>
static class Svg
{
    public static string N(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);

    /// <summary>Polígono fechado com o acabamento de canto do tema. Raio 0 mantém o canto vivo.</summary>
    public static string Poly(Corner corner, params (double X, double Y, double R)[] pts)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < pts.Length; i++)
        {
            var p = pts[i];
            var a = pts[(i + pts.Length - 1) % pts.Length];
            var b = pts[(i + 1) % pts.Length];
            var (ax, ay, al) = Dir(p, a);
            var (bx, by, bl) = Dir(p, b);
            var r = Math.Min(p.R, Math.Min(al, bl) / 2);
            void To(char c, double x, double y) => sb.Append(c).Append(N(x)).Append(' ').Append(N(y)).Append(' ');
            var first = i == 0 ? 'M' : 'L';
            if (r <= 0) { To(first, p.X, p.Y); continue; }
            double x1 = p.X + ax * r, y1 = p.Y + ay * r, x2 = p.X + bx * r, y2 = p.Y + by * r;
            To(first, x1, y1);
            switch (corner)
            {
                case Corner.Round:
                    sb.Append('Q').Append(N(p.X)).Append(' ').Append(N(p.Y)).Append(' ').Append(N(x2)).Append(' ').Append(N(y2)).Append(' ');
                    break;
                case Corner.Chamfer:
                    To('L', x2, y2);
                    break;
                default: // degraus, como em pixel art
                    To('L', x1 + bx * r / 2, y1 + by * r / 2);
                    To('L', p.X + (ax + bx) * r / 2, p.Y + (ay + by) * r / 2);
                    To('L', x2 + ax * r / 2, y2 + ay * r / 2);
                    To('L', x2, y2);
                    break;
            }
        }
        return sb.Append('Z').ToString();
    }

    static (double, double, double) Dir((double X, double Y, double R) from, (double X, double Y, double R) to)
    {
        double dx = to.X - from.X, dy = to.Y - from.Y, l = Math.Sqrt(dx * dx + dy * dy);
        return l == 0 ? (0, 0, 0) : (dx / l, dy / l, l);
    }

    public static string Rect(Corner c, double x, double y, double w, double h, double r) =>
        Poly(c, (x, y, r), (x + w, y, r), (x + w, y + h, r), (x, y + h, r));

    public static string Path(string d, string fill, string? stroke = null, double width = 0, string extra = "") =>
        $"<path d=\"{d}\" fill=\"{fill}\"" + (stroke is null || width <= 0 ? "" : $" stroke=\"{stroke}\" stroke-width=\"{N(width)}\" stroke-linejoin=\"round\" stroke-linecap=\"round\"") + (extra.Length > 0 ? " " + extra : "") + "/>";

    public static string Linear(string id, double x1, double y1, double x2, double y2, params (double At, string Color, double Opacity)[] stops) =>
        $"<linearGradient id=\"{id}\" gradientUnits=\"userSpaceOnUse\" x1=\"{N(x1)}\" y1=\"{N(y1)}\" x2=\"{N(x2)}\" y2=\"{N(y2)}\">" +
        string.Concat(stops.Select(s => $"<stop offset=\"{N(s.At)}\" stop-color=\"{s.Color}\"" + (s.Opacity < 1 ? $" stop-opacity=\"{N(s.Opacity)}\"" : "") + "/>")) + "</linearGradient>";

    public static string Document(string defs, string body) =>
        $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 256 256\" width=\"256\" height=\"256\"><defs>{defs}</defs>{body}</svg>";
}
