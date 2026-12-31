using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;

namespace NexoThemes.IconManager;

/// <summary>Gera ICO em todas as resoluções exigidas pelo Windows, a partir de SVG, PNG, JPG, BMP, WebP ou ICO.</summary>
public sealed class IconFactory(IImageRenderer renderer)
{
    public const long MaxInput = 32 * 1024 * 1024;

    /// <param name="svg">Recebe verdadeiro para os tamanhos de 16 a 32, que usam um desenho simplificado.</param>
    public byte[] FromSvg(Func<bool, string> svg)
    {
        string small = svg(true), large = svg(false);
        return IcoCodec.EncodeIcon(IcoCodec.IconSizes.Select(s => renderer.RenderSvg(s <= 32 ? small : large, s)), renderer.EncodePng);
    }

    public byte[] FromFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length is 0 or > MaxInput) throw new NexoException(Loc.T("O arquivo está vazio ou é grande demais: {0}", info.Name));
        return FromBytes(File.ReadAllBytes(path));
    }

    public byte[] FromBytes(byte[] data)
    {
        switch (ImageProbe.Detect(data))
        {
            case ".ico":
                IcoCodec.ReadEntries(data, cursor: false);
                return data; // já é um ícone válido: preserva o original
            case ".svg":
                var svg = SvgGuard.Check(data);
                return FromSvg(_ => svg);
            case ".png" or ".jpg" or ".bmp" or ".webp":
                if (ImageProbe.Size(data) is null) throw new NexoException(Loc.T("A imagem está corrompida ou é grande demais."));
                return IcoCodec.EncodeIcon(IcoCodec.IconSizes.Select(s => renderer.DecodeSquare(data, s)), renderer.EncodePng);
            default:
                throw new NexoException(Loc.T("Formato não suportado. Use ICO, PNG ou SVG."));
        }
    }

    /// <summary>Coloca o ícone original de um atalho sobre a moldura do tema.</summary>
    public byte[] Compose(Func<bool, string> tile, byte[] originalPng) =>
        IcoCodec.EncodeIcon(IcoCodec.IconSizes.Select(s =>
        {
            var plate = renderer.RenderSvg(tile(s <= 32), s);
            var inner = (int)Math.Round(s * (s <= 32 ? 0.72 : 0.60));
            var at = (s - inner) / 2;
            return plate.Place(renderer.DecodeSquare(originalPng, inner), at, at);
        }), renderer.EncodePng);

    /// <summary>Miniatura em PNG de um ICO, CUR ou ANI.</summary>
    public byte[] PreviewPng(byte[] data, int size)
    {
        var cursor = false;
        if (ImageProbe.Detect(data) is ".ani") data = AniCodec.Decode(data).Frames[0];
        if (data.Length > 2) cursor = data[2] == 2;
        var (png, raster) = IcoCodec.Extract(data, size, cursor);
        return png ?? renderer.EncodePng(raster!);
    }
}
