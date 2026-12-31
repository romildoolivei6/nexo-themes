using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.ThemeEngine.Art;
using NexoThemes.UI.Services;

namespace NexoThemes.UI.ViewModels;

/// <summary>Escolha de estilo, cor e símbolo para desenhar um ícone de pasta, com prévia imediata.</summary>
public sealed class IconBuilder : ObservableObject
{
    readonly AppServices _services;
    readonly Action _changed;
    Option<string> _style;
    Option<string> _glyph;
    Rgb _color = Rgb.Parse("#2F8F9D");
    object? _preview;
    string? _library;
    int _version;

    public IconBuilder(AppServices services, Action? changed = null)
    {
        _services = services;
        _changed = changed ?? (() => { });
        Styles = [.. ArtStyles.All.Select(s => new Option<string>(s.Id, s.Label))];
        Glyphs = [.. ThemeEngine.Art.Glyphs.All.Select(g => new Option<string>(g.Id, Loc.T(g.Label)))];
        _style = Styles[5];
        _glyph = Glyphs[0];
        PickColor = Command.Of<Rgb>(c => Color = c);
        PickFromLibrary = new(() => { if (_services.Dialogs.PickIcon(Loc.T("Escolher ícone"), IconCategory.Folder) is { } p) UseFile(p); });
        ClearFile = new(() => UseFile(null), () => File is not null);
        _ = Render();
    }

    public IReadOnlyList<Option<string>> Styles { get; }
    public IReadOnlyList<Option<string>> Glyphs { get; }
    public static IReadOnlyList<Rgb> Swatches { get; } =
        [.. "#F2C14E #F08A3C #E0533D #D6457F #B45BD0 #7A5AE0 #3F6FE0 #1E9BD7 #18A999 #3BA55D #8BB43C #A98467 #8E9AAF #5B6472 #2B3038 #F4F5F7".Split(' ').Select(Rgb.Parse)];
    public Option<string> Style { get => _style; set { if (value is not null && Set(ref _style, value)) _ = Render(); } }
    public Option<string> Glyph { get => _glyph; set { if (value is not null && Set(ref _glyph, value)) _ = Render(); } }
    public Rgb Color { get => _color; set { if (Set(ref _color, value)) { Raise(nameof(ColorHex)); _ = Render(); } } }
    public string ColorHex { get => _color.ToHex(); set { if (Rgb.TryParse(value, out var c)) Color = c; Raise(); } }
    /// <summary>Ícone pronto escolhido na biblioteca; quando presente, substitui o desenho.</summary>
    public string? File => _library;
    public bool IsDrawing => _library is null;
    public object? Preview { get => _preview; private set => Set(ref _preview, value); }
    public Command PickColor { get; }
    public Command PickFromLibrary { get; }
    public Command ClearFile { get; }

    public void UseFile(string? path)
    {
        _library = path;
        Raise(nameof(File)); Raise(nameof(IsDrawing));
        _ = Render();
        Command.Requery();
    }

    async Task Render()
    {
        var version = ++_version;
        var (file, style, color, glyph) = (_library, Style.Value, Color, Glyph.Value);
        try
        {
            object preview = file is not null ? file : await Task.Run(() =>
                _services.Renderer.EncodePng(_services.Renderer.RenderSvg(IconArt.Folder(style, ThemeEngine.IconPainter.PaletteFor(style, color), glyph, false), 256)));
            // Descarta desenhos atrasados quando a cor muda depressa.
            if (version == _version) { Preview = preview; _changed(); }
        }
        catch (Exception e) { Command.OnError(e); }
    }

    /// <summary>Caminho de um .ico pronto para aplicar. Chamar fora da thread de interface.</summary>
    public string Build(bool saveToLibrary)
    {
        if (_library is not null) return _library;
        var data = _services.Painter.Folder(Style.Value, Color, Glyph.Value);
        if (!saveToLibrary) return _services.Applied.Persist(data, ".ico");
        var name = Glyph.Value.Length == 0 ? Style.Label : $"{Style.Label} {Glyph.Label.ToLowerInvariant()}";
        return _services.Icons.Add(data, name, IconManager.IconLibrary.CreatedCategory, Style.Label, Color).Path;
    }
}
