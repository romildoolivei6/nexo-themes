using NexoThemes.Core.Common;
using NexoThemes.Core.Models;

namespace NexoThemes.Core.Abstractions;

/// <summary>
/// Sabe ler, aplicar e desfazer um tipo de personalização do Windows.
/// Cada provedor altera somente os valores que declara em docs/ALTERACOES-NO-WINDOWS.md.
/// </summary>
public interface IChangeProvider
{
    string Kind { get; }
    /// <summary>Lê o estado atual do alvo. Precisa conter tudo que <see cref="Restore"/> usa.</summary>
    string Capture(string key);
    void Apply(string key, string desired);
    /// <param name="original">Estado capturado antes da mudança.</param>
    /// <param name="applied">Estado capturado logo depois da mudança; serve para notar alterações externas.</param>
    /// <param name="force">Restaura mesmo que o item tenha sido alterado fora do aplicativo.</param>
    RestoreOutcome Restore(string key, string original, string? applied, bool force);
    /// <summary>Avisa o Windows depois de um lote.</summary>
    void NotifyShell(IReadOnlyCollection<string> keys);
}

/// <summary>Diário persistente que torna toda alteração reversível, inclusive após uma queda.</summary>
public interface IChangeJournal
{
    long Begin(string title, string? themeId);
    /// <summary>Grava o estado anterior ANTES de a alteração acontecer.</summary>
    long AddPending(long operationId, ChangeRequest request, string before);
    void MarkApplied(long changeId, string after);
    void MarkFailed(long changeId, string error);
    void MarkReverted(long changeId);
    void Complete(long operationId, OperationStatus status);
    IReadOnlyList<OperationInfo> Operations(int limit = 200);
    IReadOnlyList<ChangeRecord> Changes(long operationId);
    /// <summary>Alteração mais recente ainda em vigor para o alvo.</summary>
    ChangeRecord? Current(string kind, string key);
    IReadOnlyList<ChangeRecord> AllCurrent();
    IReadOnlyList<BaselineRecord> Baselines();
    BaselineRecord? Baseline(string kind, string key);
    /// <summary>Encerra o acompanhamento do alvo: some o original e as mudanças ficam como revertidas.</summary>
    void Forget(string kind, string key);
    IReadOnlyList<OperationInfo> Interrupted();
}

/// <summary>Consulta o Windows sem alterar nada.</summary>
public interface IWindowsEnvironment
{
    WindowsVersionInfo Version { get; }
    IReadOnlyList<KnownFolderInfo> KnownFolders();
    /// <summary>Outras pastas do perfil que têm ícone próprio: Contatos, Favoritos, Links, Jogos Salvos...</summary>
    IReadOnlyList<KnownFolderInfo> OtherProfileFolders();
    IReadOnlyList<CloudItem> CloudItems();
    /// <summary>Se o Explorador tem Início e Galeria na barra lateral (Windows 11).</summary>
    bool HasNavigationItem(string systemKey);
    IReadOnlyList<DriveDescription> Drives();
    IReadOnlyList<ShortcutInfo> DesktopShortcuts();
    IReadOnlyList<MonitorInfo> Monitors();
    AppearanceSettings CurrentAppearance();
    WallpaperState CurrentWallpaper();
    Dictionary<string, string> CurrentCursors();
    /// <summary>Motivo pelo qual a pasta não pode ser personalizada, ou nulo se puder.</summary>
    string? FolderRestriction(string path);
    /// <summary>Ícone que o Explorador mostra hoje para o item, em PNG.</summary>
    byte[]? ShellIconPng(string pathOrSystemKey, int size);
}

/// <summary>Conversão de imagens. A implementação fica no IconManager.</summary>
public interface IImageRenderer
{
    /// <summary>Desenha um SVG em um quadrado, em RGBA não pré-multiplicado.</summary>
    RasterImage RenderSvg(string svg, int size);
    /// <summary>Lê PNG, JPG, BMP ou WebP e encaixa em um quadrado transparente.</summary>
    RasterImage DecodeSquare(byte[] data, int size);
    (int Width, int Height) Measure(byte[] data);
    byte[] EncodePng(RasterImage image);
    /// <summary>Converte para JPG ou PNG com largura e altura máximas, preservando a proporção.</summary>
    byte[] Convert(byte[] data, int maxWidth, int maxHeight, bool jpeg, int quality = 92);
    /// <summary>Cor predominante, ignorando áreas transparentes.</summary>
    Rgb DominantColor(byte[] data);
}

/// <summary>Imagem RGBA de 8 bits por canal, alfa não pré-multiplicado.</summary>
public sealed record RasterImage(int Width, int Height, byte[] Rgba)
{
    public static RasterImage Blank(int size) => new(size, size, new byte[size * size * 4]);

    /// <summary>Sobrepõe outra imagem de mesmo tamanho.</summary>
    public RasterImage Over(RasterImage top)
    {
        if (top.Width != Width || top.Height != Height) throw new ArgumentException("Tamanhos diferentes.");
        var o = new byte[Rgba.Length];
        for (var i = 0; i < o.Length; i += 4)
        {
            double at = top.Rgba[i + 3] / 255d, ab = Rgba[i + 3] / 255d, a = at + ab * (1 - at);
            o[i + 3] = (byte)Math.Round(a * 255);
            if (a <= 0) continue;
            for (var c = 0; c < 3; c++)
                o[i + c] = (byte)Math.Round((top.Rgba[i + c] * at + Rgba[i + c] * ab * (1 - at)) / a);
        }
        return new(Width, Height, o);
    }

    /// <summary>Posiciona uma imagem menor dentro desta.</summary>
    public RasterImage Place(RasterImage inner, int x, int y)
    {
        var canvas = new byte[Rgba.Length];
        for (var r = 0; r < inner.Height; r++)
            Array.Copy(inner.Rgba, r * inner.Width * 4, canvas, ((r + y) * Width + x) * 4, inner.Width * 4);
        return Over(new(Width, Height, canvas));
    }
}

public interface ILog
{
    void Info(string message);
    void Error(string message, Exception? ex = null);
}
