namespace NexoThemes.ThemeEngine.Art;

public sealed record GlyphInfo(string Id, string Label);

/// <summary>Símbolos desenhados em uma caixa de 100 × 100. O marcador § recebe a cor; ¤ recebe a cor de fundo.</summary>
public static class Glyphs
{
    public static readonly IReadOnlyList<GlyphInfo> All =
    [
        new("", "Sem símbolo"), new("document", "Documento"), new("download", "Seta"), new("picture", "Imagem"),
        new("music", "Música"), new("video", "Vídeo"), new("monitor", "Monitor"), new("code", "Código"),
        new("briefcase", "Maleta"), new("person", "Pessoa"), new("star", "Estrela"), new("heart", "Coração"),
        new("lock", "Cadeado"), new("game", "Jogos"), new("cloud", "Nuvem"), new("camera", "Câmera"),
        new("book", "Livro"), new("chart", "Gráfico"), new("home", "Casa"), new("bolt", "Raio"), new("globe", "Globo"),
    ];

    static string S(string d, double w = 10) => $"<path d=\"{d}\" fill=\"none\" stroke=\"§\" stroke-width=\"{Svg.N(w)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>";
    static string F(string d) => $"<path d=\"{d}\" fill=\"§\" fill-rule=\"evenodd\"/>";
    static string B(string d, double w = 7) => $"<path d=\"{d}\" fill=\"none\" stroke=\"¤\" stroke-width=\"{Svg.N(w)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>";

    static readonly Dictionary<string, string> Shapes = new()
    {
        ["document"] = F("M24 8h34l20 20v58a6 6 0 0 1-6 6H24a6 6 0 0 1-6-6V14a6 6 0 0 1 6-6Z") + B("M33 46h30M33 60h30M33 74h18"),
        ["download"] = F("M42 8h16v36h20L50 72 22 44h20Z") + F("M14 80h72v12H14Z"),
        ["picture"] = F("M16 14h68a8 8 0 0 1 8 8v56a8 8 0 0 1-8 8H16a8 8 0 0 1-8-8V22a8 8 0 0 1 8-8ZM30 28a8 8 0 1 0 .1 0ZM18 76h64L60 42 44 64l-9-10Z"),
        ["music"] = F("M36 18 84 8v60a14 13 0 1 1-10-12.500V30L46 36v42a14 13 0 1 1-10-12.500Z"),
        ["video"] = F("M14 22h72a8 8 0 0 1 8 8v40a8 8 0 0 1-8 8H14a8 8 0 0 1-8-8V30a8 8 0 0 1 8-8ZM40 35v30l27-15Z"),
        ["monitor"] = F("M12 14h76a6 6 0 0 1 6 6v46a6 6 0 0 1-6 6H12a6 6 0 0 1-6-6V20a6 6 0 0 1 6-6ZM16 24v38h68V24ZM36 78h28l4 10H32Z"),
        ["code"] = S("M30 26 8 50l22 24M70 26l22 24-22 24M58 16 42 84"),
        ["briefcase"] = F("M36 12h28a8 8 0 0 1 8 8v8h14a6 6 0 0 1 6 6v18H8V34a6 6 0 0 1 6-6h14v-8a8 8 0 0 1 8-8ZM37 21v7h26v-7ZM8 60h34v8h16v-8h34v22a6 6 0 0 1-6 6H14a6 6 0 0 1-6-6Z"),
        ["person"] = F("M50 8a20 20 0 1 0 .1 0ZM50 54c26 0 38 14 38 34v4H12v-4c0-20 12-34 38-34Z"),
        ["star"] = F("M50 6 63.500 35.500 95 39.500 71.800 61.500 77.800 93 50 77.600 22.200 93 28.200 61.500 5 39.500 36.500 35.500Z"),
        ["heart"] = F("M50 90C14 64 6 46 6 32A23 23 0 0 1 50 23 23 23 0 0 1 94 32C94 46 86 64 50 90Z"),
        ["lock"] = F("M20 44h60a6 6 0 0 1 6 6v36a6 6 0 0 1-6 6H20a6 6 0 0 1-6-6V50a6 6 0 0 1 6-6ZM50 58a7 7 0 0 0-4 12.700V80h8v-9.300A7 7 0 0 0 50 58Z") + S("M30 42V30a20 20 0 0 1 40 0v12"),
        ["game"] = F("M28 26h44c14 0 22 14 24 36 1 12-3 18-10 18-8 0-12-14-20-14H34c-8 0-12 14-20 14-7 0-11-6-10-18 2-22 10-36 24-36ZM30 36v7h-7v8h7v7h8v-7h7v-8h-7v-7ZM68 34a5 5 0 1 0 .1 0ZM60 45a5 5 0 1 0 .1 0Z"),
        ["cloud"] = F("M28 82a22 22 0 0 1-3-43.800 28 28 0 0 1 53.500 5.300A19.500 19.500 0 0 1 76 82Z"),
        ["camera"] = F("M34 18h32l7 12h13a8 8 0 0 1 8 8v38a8 8 0 0 1-8 8H14a8 8 0 0 1-8-8V38a8 8 0 0 1 8-8h13ZM50 38a18 18 0 1 0 .1 0ZM50 47a9 9 0 1 0 .1 0Z"),
        ["book"] = F("M8 18c16-4 30-2 38 6v62c-8-7-22-9-38-5ZM92 18c-16-4-30-2-38 6v62c8-7 22-9 38-5Z"),
        ["chart"] = F("M10 54h18v36H10ZM41 32h18v58H41ZM72 12h18v78H72Z"),
        ["home"] = F("M50 10 94 48H82v40H59V62H41v26H18V48H6Z"),
        ["bolt"] = F("M58 4 18 56h26l-8 40 46-56H54Z"),
        ["globe"] = S("M50 10a40 40 0 1 0 .1 0ZM50 10c-24 24-24 56 0 80M50 10c24 24 24 56 0 80M12 38h76M12 62h76", 8),
    };

    public static bool Exists(string id) => id.Length == 0 || Shapes.ContainsKey(id);

    /// <summary>Símbolo centralizado em (cx, cy) com o lado indicado.</summary>
    public static string Draw(string id, double cx, double cy, double size, string color, string cut)
    {
        if (!Shapes.TryGetValue(id, out var shape)) return "";
        var k = size / 100;
        return $"<g transform=\"translate({Svg.N(cx - size / 2)} {Svg.N(cy - size / 2)}) scale({k.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)})\">{shape.Replace("§", color).Replace("¤", cut)}</g>";
    }
}
