using System.Xml;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;

namespace NexoThemes.IconManager;

/// <summary>Recusa SVG com scripts, entidades ou referências externas antes de entregá-lo ao desenhista.</summary>
public static class SvgGuard
{
    const int MaxBytes = 4 * 1024 * 1024, MaxElements = 20_000;
    static readonly HashSet<string> Forbidden = new(StringComparer.OrdinalIgnoreCase) { "script", "foreignObject", "iframe", "image", "feImage", "handler", "audio", "video" };

    public static string Check(byte[] data)
    {
        if (data.Length > MaxBytes) throw new NexoException(Loc.T("O arquivo SVG é grande demais."));
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, MaxCharactersInDocument = MaxBytes };
        try
        {
            using var r = XmlReader.Create(new MemoryStream(data), settings);
            int count = 0, uses = 0;
            var root = true;
            while (r.Read())
            {
                if (r.NodeType != XmlNodeType.Element) continue;
                if (root && r.LocalName != "svg") throw Reject();
                root = false;
                if (++count > MaxElements || r.Depth > 64 || Forbidden.Contains(r.LocalName) || r.LocalName == "use" && ++uses > 200) throw Reject();
                for (var i = 0; i < r.AttributeCount; i++)
                {
                    r.MoveToAttribute(i);
                    var v = r.Value.Trim();
                    if (r.LocalName.StartsWith("on", StringComparison.OrdinalIgnoreCase)) throw Reject();
                    if (r.LocalName == "href" && !v.StartsWith('#')) throw Reject();
                    if (v.Contains("url(", StringComparison.OrdinalIgnoreCase) && System.Text.RegularExpressions.Regex.IsMatch(v, @"url\(\s*['""]?\s*[^#'""\s]", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) throw Reject();
                }
                r.MoveToElement();
            }
            if (root) throw Reject();
        }
        catch (XmlException e) { throw new NexoException(Loc.T("O arquivo SVG é inválido."), e); }
        using var reader = new StreamReader(new MemoryStream(data));
        return reader.ReadToEnd();
    }

    static NexoException Reject() => new(Loc.T("O SVG contém recursos não permitidos (scripts, imagens ou vínculos externos)."));
}
