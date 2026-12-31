using System.Text;

namespace NexoThemes.WindowsIntegration;

/// <summary>
/// Edita somente as chaves de ícone de um desktop.ini e devolve o restante exatamente como estava
/// (nome localizado de Documentos, dicas, tipo de pasta etc.).
/// </summary>
public sealed class DesktopIni
{
    public const string Section = ".ShellClassInfo";
    static readonly string[] IconKeys = ["IconResource", "IconFile", "IconIndex"];

    readonly List<string> _lines;
    DesktopIni(List<string> lines) => _lines = lines;

    public static DesktopIni Parse(byte[]? content)
    {
        if (content is null || content.Length == 0) return new([]);
        var text = Decode(content);
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return new(lines);
    }

    static string Decode(byte[] b)
    {
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(0).GetString(b); // página de código ANSI do usuário
    }

    /// <summary>UTF-16 com BOM: o único formato que o Explorador lê sem perder acentos no caminho.</summary>
    public byte[] ToBytes() => [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(string.Join("\r\n", _lines) + "\r\n")];

    public bool IsEmpty => _lines.All(string.IsNullOrWhiteSpace);

    (int Start, int End) FindSection()
    {
        var start = _lines.FindIndex(l => l.Trim().Equals($"[{Section}]", StringComparison.OrdinalIgnoreCase));
        if (start < 0) return (-1, -1);
        var end = _lines.FindIndex(start + 1, l => l.TrimStart().StartsWith('['));
        return (start, end < 0 ? _lines.Count : end);
    }

    static bool IsKey(string line, string key)
    {
        var eq = line.IndexOf('=');
        return eq > 0 && line[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase);
    }

    public string? Get(string key)
    {
        var (s, e) = FindSection();
        if (s < 0) return null;
        var line = _lines.Skip(s + 1).Take(e - s - 1).FirstOrDefault(l => IsKey(l, key));
        return line?[(line.IndexOf('=') + 1)..].Trim();
    }

    public Dictionary<string, string> IconValues() =>
        IconKeys.Select(k => (k, v: Get(k))).Where(x => x.v is not null).ToDictionary(x => x.k, x => x.v!);

    public void SetIcon(string iconPath) => SetIconValues(new() { ["IconResource"] = iconPath + ",0" });

    /// <summary>Troca o conjunto de chaves de ícone; vazio remove todas e, se sobrar nada, a própria seção.</summary>
    public void SetIconValues(Dictionary<string, string> values)
    {
        var (s, e) = FindSection();
        if (s < 0)
        {
            if (values.Count == 0) return;
            if (_lines.Count > 0 && _lines[^1].Length > 0) _lines.Add("");
            _lines.Add($"[{Section}]");
            s = _lines.Count - 1;
            e = _lines.Count;
        }
        for (var i = e - 1; i > s; i--)
            if (IconKeys.Any(k => IsKey(_lines[i], k))) _lines.RemoveAt(i);
        _lines.InsertRange(s + 1, values.Select(v => $"{v.Key}={v.Value}"));
        (s, e) = FindSection();
        if (values.Count == 0 && _lines.Skip(s + 1).Take(e - s - 1).All(string.IsNullOrWhiteSpace)) _lines.RemoveRange(s, e - s);
    }
}
