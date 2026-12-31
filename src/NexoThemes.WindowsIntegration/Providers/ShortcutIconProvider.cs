using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration.Providers;

/// <summary>Ícone de atalhos .lnk (IShellLink) e .url (chaves IconFile/IconIndex). O destino do atalho nunca é tocado.</summary>
public sealed class ShortcutIconProvider : IChangeProvider
{
    sealed record State(string Bytes, int Attributes, string Icon, int Index);

    public string Kind => ChangeKinds.Shortcut;
    static bool IsUrl(string path) => path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);

    public string Capture(string key)
    {
        var info = new FileInfo(key);
        if (!info.Exists) throw new FileNotFoundException(key);
        if (info.Length > 1024 * 1024) throw new NexoException(Loc.T("O atalho é grande demais para ser alterado com segurança."));
        var bytes = File.ReadAllBytes(key);
        var (icon, index) = ReadIcon(key, bytes);
        return Json.Write(new State(Convert.ToBase64String(bytes), (int)info.Attributes, icon, index));
    }

    static (string, int) ReadIcon(string path, byte[] bytes)
    {
        if (!IsUrl(path)) return Shell.ShortcutIcon(path);
        var ini = UrlFile.Parse(bytes);
        return (ini.Get("IconFile") ?? "", int.TryParse(ini.Get("IconIndex"), out var i) ? i : 0);
    }

    public void Apply(string key, string desired)
    {
        var icon = Json.Read<IconRequest>(desired).Icon;
        if (!File.Exists(icon)) throw new NexoException(Loc.T("O ícone escolhido não foi encontrado."));
        SetIcon(key, icon, 0);
    }

    static void SetIcon(string path, string icon, int index)
    {
        if (IsUrl(path))
        {
            var ini = UrlFile.Parse(File.ReadAllBytes(path));
            ini.Set("IconFile", icon.Length == 0 ? null : icon);
            ini.Set("IconIndex", icon.Length == 0 ? null : index.ToString());
            File.WriteAllBytes(path, ini.ToBytes());
        }
        else Shell.UseShortcut(path, true, l => l.SetIconLocation(icon, index));
    }

    public RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        if (!File.Exists(key)) return RestoreOutcome.TargetMissing;
        var before = Json.Read<State>(original);
        var now = File.ReadAllBytes(key);
        var after = applied is null ? null : Json.Read<State>(applied);
        if (force || after is null || Convert.ToBase64String(now) == after.Bytes)
        {
            File.WriteAllBytes(key, Convert.FromBase64String(before.Bytes));
            return RestoreOutcome.Restored;
        }
        var (icon, _) = ReadIcon(key, now);
        if (!icon.Equals(after.Icon, StringComparison.OrdinalIgnoreCase)) return RestoreOutcome.KeptExternalChange;
        // O Windows atualizou outros dados do atalho: devolve só o ícone.
        SetIcon(key, before.Icon, before.Index);
        return RestoreOutcome.Restored;
    }

    public void NotifyShell(IReadOnlyCollection<string> keys)
    {
        foreach (var k in keys) Shell.NotifyItem(k);
    }
}

/// <summary>Edição pontual da seção [InternetShortcut], preservando os bytes das demais linhas.</summary>
public sealed class UrlFile
{
    // Latin-1 mapeia cada byte em um caractere: nada se perde, seja qual for a página de código original.
    static readonly System.Text.Encoding Raw = System.Text.Encoding.Latin1;
    readonly List<string> _lines;
    UrlFile(List<string> lines) => _lines = lines;
    public static UrlFile Parse(byte[] data) => new([.. Raw.GetString(data).Split('\n').Select(l => l.TrimEnd('\r'))]);

    (int, int) Section()
    {
        var s = _lines.FindIndex(l => l.Trim().Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase));
        if (s < 0) throw new NexoException(Loc.T("O atalho de internet é inválido."));
        var e = _lines.FindIndex(s + 1, l => l.StartsWith('['));
        return (s, e < 0 ? _lines.Count : e);
    }

    int Find(string key)
    {
        var (s, e) = Section();
        for (var i = s + 1; i < e; i++) if (_lines[i].StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    public string? Get(string key)
    {
        var i = Find(key);
        if (i < 0) return null;
        var raw = Raw.GetBytes(_lines[i][(key.Length + 1)..]);
        return Ansi.GetString(raw);
    }

    public void Set(string key, string? value)
    {
        var i = Find(key);
        if (value is null) { if (i >= 0) _lines.RemoveAt(i); return; }
        if (Ansi.GetString(Ansi.GetBytes(value)) != value) throw new NexoException(Loc.T("O caminho do ícone usa caracteres que atalhos de internet não aceitam."));
        var line = $"{key}={Raw.GetString(Ansi.GetBytes(value))}";
        if (i >= 0) _lines[i] = line; else _lines.Insert(Section().Item1 + 1, line);
    }

    static System.Text.Encoding Ansi
    {
        get
        {
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            return System.Text.Encoding.GetEncoding(0);
        }
    }

    public byte[] ToBytes() => Raw.GetBytes(string.Join("\r\n", _lines));
}
