using System.Security;
using Microsoft.Win32;

namespace NexoThemes.WindowsIntegration;

/// <summary>Um valor do Registro como estava: ausente ou com tipo e conteúdo.</summary>
public sealed record RegistryItem(string Key, string Name, bool Exists, RegistryValueKind Kind, string? Data);

/// <summary>Fotografia de valores específicos do Registro. Nunca exporta nem restaura chaves inteiras.</summary>
public sealed record RegistrySnapshot(List<RegistryItem> Items)
{
    public static RegistrySnapshot Read(RegistryKey root, IEnumerable<(string Key, string Name)> values)
    {
        var list = new List<RegistryItem>();
        foreach (var (key, name) in values)
        {
            using var k = root.OpenSubKey(key);
            var value = k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            list.Add(value is null ? new(key, name, false, RegistryValueKind.None, null) : Encode(key, name, k!.GetValueKind(name), value));
        }
        return new(list);
    }

    static RegistryItem Encode(string key, string name, RegistryValueKind kind, object value) => new(key, name, true, kind, kind switch
    {
        RegistryValueKind.DWord => ((uint)(int)value).ToString(),
        RegistryValueKind.QWord => ((ulong)(long)value).ToString(),
        RegistryValueKind.Binary => Convert.ToBase64String((byte[])value),
        RegistryValueKind.MultiString => string.Join('\0', (string[])value),
        RegistryValueKind.String or RegistryValueKind.ExpandString => (string)value,
        _ => throw new NotSupportedException($"Tipo de valor não suportado: {kind}"),
    });

    static object Decode(RegistryItem i) => i.Kind switch
    {
        RegistryValueKind.DWord => unchecked((int)uint.Parse(i.Data!)),
        RegistryValueKind.QWord => unchecked((long)ulong.Parse(i.Data!)),
        RegistryValueKind.Binary => Convert.FromBase64String(i.Data!),
        RegistryValueKind.MultiString => i.Data!.Split('\0'),
        _ => i.Data!,
    };

    public RegistryItem? Find(string key, string name) =>
        Items.FirstOrDefault(i => i.Key.Equals(key, StringComparison.OrdinalIgnoreCase) && i.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    static bool Same(RegistryItem a, RegistryItem b) => a.Exists == b.Exists && (!a.Exists || a.Kind == b.Kind && a.Data == b.Data);

    /// <summary>
    /// Restaura valor a valor. Se alguém mudou um deles depois do Nexo Themes, esse valor fica como está
    /// (a menos que <paramref name="force"/> seja verdadeiro).
    /// </summary>
    /// <returns>Quantidade de valores mantidos por mudança externa.</returns>
    public int Restore(RegistryKey root, RegistrySnapshot? applied, bool force)
    {
        var kept = 0;
        foreach (var original in Items)
        {
            var current = Read(root, [(original.Key, original.Name)]).Items[0];
            if (Same(current, original)) continue;
            if (!force && applied?.Find(original.Key, original.Name) is { } a && !Same(current, a)) { kept++; continue; }
            Write(root, original);
        }
        if (kept == 0)
            foreach (var key in Items.Where(i => !i.Exists).Select(i => i.Key).Distinct()) PruneEmpty(root, key);
        return kept;
    }

    static void Write(RegistryKey root, RegistryItem i)
    {
        if (i.Exists)
        {
            using var k = root.CreateSubKey(i.Key, writable: true);
            k.SetValue(i.Name, Decode(i), i.Kind);
        }
        else
        {
            using var k = root.OpenSubKey(i.Key, writable: true);
            k?.DeleteValue(i.Name, throwOnMissingValue: false);
        }
    }

    /// <summary>Remove apenas chaves vazias em ramos que o próprio aplicativo cria.</summary>
    static void PruneEmpty(RegistryKey root, string key)
    {
        if (!key.EndsWith(@"\DefaultIcon", StringComparison.OrdinalIgnoreCase)) return;
        for (var level = 0; level < 2; level++)
        {
            using (var k = root.OpenSubKey(key))
                if (k is null || k.ValueCount > 0 || k.SubKeyCount > 0) return;
            try { root.DeleteSubKey(key, throwOnMissingSubKey: false); }
            catch (Exception e) when (e is UnauthorizedAccessException or SecurityException or InvalidOperationException) { return; }
            key = key[..key.LastIndexOf('\\')];
        }
    }
}
