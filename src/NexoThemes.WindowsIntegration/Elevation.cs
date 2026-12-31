using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;
using NexoThemes.WindowsIntegration.Providers;

namespace NexoThemes.WindowsIntegration;

/// <summary>
/// Operações que pedem administrador porque valem para todo o computador: ícone de unidade para todos os usuários
/// e ícone padrão de pasta. O processo elevado aceita só estes verbos, valida os argumentos e copia o ícone para uma pasta
/// em que apenas administradores escrevem.
/// </summary>
public static class ElevatedDriveIcon
{
    public const string SetVerb = "--definir-icone-unidade";
    public const string ClearVerb = "--restaurar-icone-unidade";
    public const string SetFoldersVerb = "--definir-icone-pastas";
    public const string ClearFoldersVerb = "--restaurar-icone-pastas";
    /// <summary>Marca, na linha de comando, um valor que não existia antes.</summary>
    const string Absent = "-";

    /// <summary>"3" é a pasta fechada e "4" a aberta. A segunda chave atende programas de 32 bits.</summary>
    internal static readonly (string Key, string Name)[] FolderValues =
    [
        (@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", "3"), (@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", "4"),
        (@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", "3"), (@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons", "4"),
    ];

    internal static string KeyPath(string letter) => $@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\DriveIcons\{DriveIconProvider.Letter(letter)}\DefaultIcon";
    static string SharedFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NexoThemes", "Unidades");

    public static bool IsElevated
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Trata os argumentos do processo elevado. Devolve nulo se não forem desta classe.</summary>
    public static int? TryRun(string[] args)
    {
        if (args.Length == 0 || args[0] is not (SetVerb or ClearVerb or SetFoldersVerb or ClearFoldersVerb)) return null;
        try
        {
            if (!IsElevated) return 5;
            switch (args[0])
            {
                case SetVerb: Set(DriveIconProvider.Letter(args[1]), args[2]); break;
                case ClearVerb: Clear(DriveIconProvider.Letter(args[1]), args.Length > 2 ? args[2] : null); break;
                case SetFoldersVerb: SetFolders(args[1]); break;
                default: ClearFolders(args[1..]); break;
            }
            CleanShared();
            return 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return 1; }
    }

    static void Set(string letter, string source)
    {
        var target = Share(source);
        using var k = Registry.LocalMachine.CreateSubKey(KeyPath(letter));
        k.SetValue("", target, RegistryValueKind.String);
    }

    static void SetFolders(string source)
    {
        var target = Share(source);
        foreach (var (key, name) in FolderValues)
        {
            using var k = Registry.LocalMachine.CreateSubKey(key);
            k.SetValue(name, target + ",0", RegistryValueKind.String);
        }
    }

    static void ClearFolders(string[] originals)
    {
        if (originals.Length != FolderValues.Length) throw new ArgumentException(null, nameof(originals));
        for (var i = 0; i < originals.Length; i++)
        {
            var (key, name) = FolderValues[i];
            if (originals[i] != Absent)
            {
                using var k = Registry.LocalMachine.CreateSubKey(key);
                k.SetValue(name, originals[i], originals[i].Contains('%') ? RegistryValueKind.ExpandString : RegistryValueKind.String);
                continue;
            }
            using (var k = Registry.LocalMachine.OpenSubKey(key, writable: true))
            {
                if (k is null) continue;
                k.DeleteValue(name, throwOnMissingValue: false);
                if (k.ValueCount > 0 || k.SubKeyCount > 0) continue;
            }
            Registry.LocalMachine.DeleteSubKey(key, throwOnMissingSubKey: false);
        }
    }

    internal static string Argument(RegistryItem i) => i.Exists ? i.Data! : Absent;

    /// <summary>Apaga da pasta compartilhada os ícones que nenhuma unidade nem o ícone padrão usa mais.</summary>
    static void CleanShared()
    {
        if (!Directory.Exists(SharedFolder)) return;
        var used = new List<string>();
        foreach (var (key, name) in FolderValues)
        {
            using var k = Registry.LocalMachine.OpenSubKey(key);
            if (k?.GetValue(name) is string v) used.Add(v);
        }
        using (var drives = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\DriveIcons"))
            foreach (var letter in drives?.GetSubKeyNames() ?? [])
            {
                using var k = drives!.OpenSubKey(letter + @"\DefaultIcon");
                if (k?.GetValue("") is string v) used.Add(v);
            }
        foreach (var file in Directory.EnumerateFiles(SharedFolder, "*.ico"))
            if (!used.Any(u => u.Contains(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)))
                try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (used.Any(u => u.Contains(SharedFolder, StringComparison.OrdinalIgnoreCase))) return;
        // Nada mais em uso: some também a pasta, se estiver vazia.
        try { Directory.Delete(SharedFolder); Directory.Delete(Path.GetDirectoryName(SharedFolder)!); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static string SharedPath(byte[] ico) => Path.Combine(SharedFolder, FileUtil.Sha256(ico)[..24] + ".ico");

    /// <summary>Se este ícone já é o padrão das pastas, para não pedir administrador à toa.</summary>
    internal static bool IsDefaultFolderIcon(string source)
    {
        var target = SharedPath(File.ReadAllBytes(source));
        if (!File.Exists(target)) return false;
        return FolderValues.All(v =>
        {
            using var k = Registry.LocalMachine.OpenSubKey(v.Key);
            return k?.GetValue(v.Name) as string == target + ",0";
        });
    }

    /// <summary>Valida o ícone e o copia para a pasta compartilhada.</summary>
    static string Share(string source)
    {
        var info = new FileInfo(source);
        if (!info.Exists || info.Length is 0 or > 4 * 1024 * 1024) throw new InvalidDataException();
        var data = File.ReadAllBytes(source);
        if (data is not [0, 0, 1, 0, ..]) throw new InvalidDataException(); // precisa ser um ICO
        CreateSharedFolder();
        var target = SharedPath(data);
        File.WriteAllBytes(target, data);
        return target;
    }

    static void CreateSharedFolder()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        const InheritanceFlags inherit = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
        void Allow(WellKnownSidType sid, FileSystemRights rights) => security.AddAccessRule(
            new(new SecurityIdentifier(sid, null), rights, inherit, PropagationFlags.None, AccessControlType.Allow));
        Allow(WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl);
        Allow(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl);
        Allow(WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAndExecute);
        var root = new DirectoryInfo(Path.GetDirectoryName(SharedFolder)!);
        // Uma pasta criada antes por um usuário comum poderia ser um desvio para outro lugar.
        if (root.Exists && root.LinkTarget is not null) throw new InvalidOperationException();
        if (!root.Exists) root.Create(security); else root.SetAccessControl(security);
        var folder = new DirectoryInfo(SharedFolder);
        if (folder.Exists && folder.LinkTarget is not null) throw new InvalidOperationException();
        if (!folder.Exists) folder.Create(security); else folder.SetAccessControl(security);
    }

    static void Clear(string letter, string? original)
    {
        if (original is not null)
        {
            using var k = Registry.LocalMachine.CreateSubKey(KeyPath(letter));
            k.SetValue("", original, RegistryValueKind.String);
            return;
        }
        var path = KeyPath(letter);
        using (var k = Registry.LocalMachine.OpenSubKey(path, writable: true)) k?.DeleteValue("", throwOnMissingValue: false);
        foreach (var p in new[] { path, path[..path.LastIndexOf('\\')] })
        {
            using (var k = Registry.LocalMachine.OpenSubKey(p))
                if (k is null || k.ValueCount > 0 || k.SubKeyCount > 0) return;
            Registry.LocalMachine.DeleteSubKey(p, throwOnMissingSubKey: false);
        }
    }

    internal static void Launch(params string[] args)
    {
        if (IsElevated)
        {
            if (TryRun(args) is not 0) throw new NexoException(Loc.T("A operação com administrador não foi concluída."));
            return;
        }
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var a in args) start.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(start) ?? throw new NexoException(Loc.T("A operação com administrador não foi concluída."));
            p.WaitForExit();
            if (p.ExitCode != 0) throw new NexoException(Loc.T("A operação com administrador não foi concluída."));
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223)
        {
            throw new NexoException(Loc.T("A permissão de administrador foi recusada."), e);
        }
    }
}

public sealed class DriveIconAllUsersProvider : RegistryIconProvider
{
    public override string Kind => ChangeKinds.DriveAllUsers;
    protected override RegistryKey Root => Registry.LocalMachine;
    protected override IEnumerable<(string, string)> Values(string key) => [(ElevatedDriveIcon.KeyPath(key), "")];

    public override void Apply(string key, string desired) =>
        ElevatedDriveIcon.Launch(ElevatedDriveIcon.SetVerb, DriveIconProvider.Letter(key), Existing(Json.Read<IconRequest>(desired).Icon));

    public override RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        var current = Capture(key);
        if (current == original) return RestoreOutcome.Restored;
        if (!force && applied is not null && current != applied) return RestoreOutcome.KeptExternalChange;
        var before = Json.Read<RegistrySnapshot>(original).Items[0];
        if (before.Exists) ElevatedDriveIcon.Launch(ElevatedDriveIcon.ClearVerb, key, before.Data!);
        else ElevatedDriveIcon.Launch(ElevatedDriveIcon.ClearVerb, key);
        return RestoreOutcome.Restored;
    }

    public override void NotifyShell(IReadOnlyCollection<string> keys)
    {
        foreach (var k in keys) Shell.NotifyItem(k + ":\\");
        Shell.NotifyIconsChanged();
    }
}

/// <summary>
/// Ícone padrão de pasta do Windows ("Shell Icons"). É o único ajuste que alcança todas as pastas de uma vez,
/// inclusive em pendrives e servidores, sem gravar nada dentro delas.
/// </summary>
public sealed class DefaultFolderIconProvider : RegistryIconProvider
{
    public const string Key = "all";
    public override string Kind => ChangeKinds.AllFolders;
    protected override RegistryKey Root => Registry.LocalMachine;
    protected override IEnumerable<(string, string)> Values(string key) => ElevatedDriveIcon.FolderValues;

    public override void Apply(string key, string desired)
    {
        var icon = Existing(Json.Read<IconRequest>(desired).Icon);
        if (!ElevatedDriveIcon.IsDefaultFolderIcon(icon)) ElevatedDriveIcon.Launch(ElevatedDriveIcon.SetFoldersVerb, icon);
    }

    public override RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        var current = Capture(key);
        if (current == original) return RestoreOutcome.Restored;
        if (!force && applied is not null && current != applied) return RestoreOutcome.KeptExternalChange;
        ElevatedDriveIcon.Launch([ElevatedDriveIcon.ClearFoldersVerb, .. Json.Read<RegistrySnapshot>(original).Items.Select(ElevatedDriveIcon.Argument)]);
        return RestoreOutcome.Restored;
    }
}
