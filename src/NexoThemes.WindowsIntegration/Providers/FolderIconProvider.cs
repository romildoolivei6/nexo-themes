using Microsoft.Win32;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration.Providers;

/// <summary>
/// Ícone de pasta pelo mecanismo nativo: chave IconResource em desktop.ini (oculto + sistema)
/// e atributo somente leitura na pasta, que é o sinal para o Explorador ler o arquivo.
/// As pastas do usuário (Documentos, Downloads...) precisam também do valor descrito em <see cref="KnownFolders"/>.
/// </summary>
public sealed class FolderIconProvider : IChangeProvider
{
    sealed record State(string? Ini, int IniAttributes, int FolderAttributes, RegistrySnapshot? Shell = null);

    public string Kind => ChangeKinds.Folder;
    static string IniPath(string folder) => Path.Combine(folder, "desktop.ini");

    public string Capture(string key)
    {
        if (!Directory.Exists(key)) throw new DirectoryNotFoundException(key);
        var ini = IniPath(key);
        var shell = KnownFolders.ByPath(key) is { } known ? RegistrySnapshot.Read(Registry.CurrentUser, KnownFolders.IconKeys(known).Select(k => (k, ""))) : null;
        return File.Exists(ini)
            ? Json.Write(new State(Convert.ToBase64String(File.ReadAllBytes(ini)), (int)File.GetAttributes(ini), (int)File.GetAttributes(key), shell))
            : Json.Write(new State(null, 0, (int)File.GetAttributes(key), shell));
    }

    public void Apply(string key, string desired)
    {
        if (FolderRules.Restriction(key) is { } reason) throw new NexoException(reason);
        var icon = Json.Read<IconRequest>(desired).Icon;
        if (!File.Exists(icon)) throw new NexoException(Loc.T("O ícone escolhido não foi encontrado."));
        var path = IniPath(key);
        var ini = DesktopIni.Parse(File.Exists(path) ? File.ReadAllBytes(path) : null);
        ini.SetIcon(icon);
        WriteIni(path, ini.ToBytes(), FileAttributes.Hidden | FileAttributes.System);
        File.SetAttributes(key, File.GetAttributes(key) | FileAttributes.ReadOnly);
        if (KnownFolders.ByPath(key) is not { } known) return;
        foreach (var k in KnownFolders.IconKeys(known))
        {
            using var r = Registry.CurrentUser.CreateSubKey(k);
            r.SetValue("", icon + ",0", RegistryValueKind.ExpandString);
        }
    }

    static void WriteIni(string path, byte[] data, FileAttributes attributes)
    {
        // Abrir um arquivo oculto/sistema para regravação falha se os atributos não forem retirados antes.
        if (File.Exists(path)) File.SetAttributes(path, FileAttributes.Normal);
        File.WriteAllBytes(path, data);
        File.SetAttributes(path, attributes);
    }

    static void DeleteIni(string path)
    {
        if (!File.Exists(path)) return;
        File.SetAttributes(path, FileAttributes.Normal);
        File.Delete(path);
    }

    public RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        if (!Directory.Exists(key)) return RestoreOutcome.TargetMissing;
        var before = Json.Read<State>(original);
        var after = applied is null ? null : Json.Read<State>(applied);
        var path = IniPath(key);
        var now = File.Exists(path) ? File.ReadAllBytes(path) : null;
        var beforeBytes = before.Ini is null ? null : Convert.FromBase64String(before.Ini);

        var untouched = force || after is null || Convert.ToBase64String(now ?? []) == (after.Ini ?? "");
        if (untouched)
        {
            // Ninguém mexeu desde então: volta byte a byte.
            if (beforeBytes is null) DeleteIni(path);
            else WriteIni(path, beforeBytes, (FileAttributes)before.IniAttributes);
        }
        else
        {
            var ini = DesktopIni.Parse(now);
            var ours = DesktopIni.Parse(Convert.FromBase64String(after!.Ini ?? "")).Get("IconResource");
            if (!string.Equals(ini.Get("IconResource"), ours, StringComparison.OrdinalIgnoreCase))
                return RestoreOutcome.KeptExternalChange; // outro programa ou o usuário já trocou o ícone
            // O arquivo mudou em outros pontos: devolve só as chaves de ícone.
            ini.SetIconValues(DesktopIni.Parse(beforeBytes).IconValues());
            if (ini.IsEmpty && beforeBytes is null) DeleteIni(path);
            else WriteIni(path, ini.ToBytes(), File.Exists(path) ? File.GetAttributes(path) : FileAttributes.Hidden | FileAttributes.System);
        }

        if (((FileAttributes)before.FolderAttributes & FileAttributes.ReadOnly) == 0)
            File.SetAttributes(key, File.GetAttributes(key) & ~FileAttributes.ReadOnly);
        if (before.Shell is { } shell && shell.Restore(Registry.CurrentUser, after?.Shell, force) > 0) return RestoreOutcome.KeptExternalChange;
        return RestoreOutcome.Restored;
    }

    public void NotifyShell(IReadOnlyCollection<string> keys)
    {
        foreach (var k in keys) Shell.NotifyItem(k);
        Shell.NotifyIconsChanged();
    }
}

/// <summary>Pastas em que o aplicativo se recusa a escrever.</summary>
public static class FolderRules
{
    public static string? Restriction(string path)
    {
        string full;
        try { full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return Loc.T("Caminho inválido."); }

        if (Path.GetPathRoot(full)?.TrimEnd('\\', '/') == full.TrimEnd('\\', '/'))
            return Loc.T("Para a raiz de uma unidade, use a tela Discos e unidades.");
        foreach (var special in Protected)
            if (special.Length > 0 && FileUtil.IsInside(full, special)) return Loc.T("Pasta do sistema: o Nexo Themes não altera pastas do Windows nem de programas.");
        var users = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (users is not null && full.Equals(users, StringComparison.OrdinalIgnoreCase))
            return Loc.T("Pasta do sistema: o Nexo Themes não altera pastas do Windows nem de programas.");
        if (!Directory.Exists(full)) return Loc.T("A pasta não existe.");
        if (new DirectoryInfo(full).LinkTarget is not null) return Loc.T("Esta pasta é um atalho para outra; personalize a pasta de destino.");
        return null;
    }

    static readonly string[] Protected =
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", "$Recycle.Bin"),
        Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", "System Volume Information"),
    ];
}
