using Microsoft.Win32;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration.Providers;

/// <summary>Conjunto de cursores do usuário: valores de HKCU\Control Panel\Cursors e SPI_SETCURSORS.</summary>
public sealed class CursorProvider : IChangeProvider
{
    public const string Key = "scheme";
    const string Path_ = @"Control Panel\Cursors";
    const string SchemeSource = "Scheme Source";

    public string Kind => ChangeKinds.Cursors;
    static IEnumerable<(string, string)> Values => [(Path_, ""), (Path_, SchemeSource), .. CursorRoles.All.Select(r => (Path_, r.Id))];

    public string Capture(string key) => Json.Write(RegistrySnapshot.Read(Registry.CurrentUser, Values));

    public static Dictionary<string, string> Read()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Path_);
        return CursorRoles.All.Select(r => (r.Id, V: k?.GetValue(r.Id) as string ?? "")).ToDictionary(x => x.Id, x => x.V);
    }

    public void Apply(string key, string desired)
    {
        var r = Json.Read<CursorRequest>(desired);
        foreach (var (role, file) in r.Files)
        {
            if (!CursorRoles.Exists(role)) throw new NexoException(Loc.T("Tipo de cursor desconhecido: {0}", role));
            if (!File.Exists(file)) throw new NexoException(Loc.T("O arquivo de cursor não foi encontrado: {0}", Path.GetFileName(file)));
        }
        using (var k = Registry.CurrentUser.CreateSubKey(Path_))
        {
            foreach (var (role, file) in r.Files) k.SetValue(role, file, RegistryValueKind.ExpandString);
            k.SetValue("", r.SchemeName, RegistryValueKind.String);
            k.SetValue(SchemeSource, 1, RegistryValueKind.DWord); // 1 = conjunto definido pelo usuário
        }
        Reload();
    }

    static void Reload() => NativeMethods.SystemParametersInfo(NativeMethods.SPI_SETCURSORS, 0, (nint)0, NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);

    public RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        var kept = Json.Read<RegistrySnapshot>(original).Restore(Registry.CurrentUser, applied is null ? null : Json.Read<RegistrySnapshot>(applied), force);
        Reload();
        return kept > 0 ? RestoreOutcome.KeptExternalChange : RestoreOutcome.Restored;
    }

    public void NotifyShell(IReadOnlyCollection<string> keys) { }
}
