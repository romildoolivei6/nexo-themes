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
/// Única operação que pede administrador: ícone de unidade para todos os usuários do computador.
/// O processo elevado aceita só estes dois verbos, com letra validada, e copia o ícone para uma pasta
/// em que apenas administradores escrevem.
/// </summary>
public static class ElevatedDriveIcon
{
    public const string SetVerb = "--definir-icone-unidade";
    public const string ClearVerb = "--restaurar-icone-unidade";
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
        if (args.Length == 0 || args[0] is not (SetVerb or ClearVerb)) return null;
        try
        {
            if (!IsElevated) return 5;
            var letter = DriveIconProvider.Letter(args[1]);
            if (args[0] == SetVerb) Set(letter, args[2]);
            else Clear(letter, args.Length > 2 ? args[2] : null);
            return 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return 1; }
    }

    static void Set(string letter, string source)
    {
        var info = new FileInfo(source);
        if (!info.Exists || info.Length is 0 or > 4 * 1024 * 1024) throw new InvalidDataException();
        var data = File.ReadAllBytes(source);
        if (data is not [0, 0, 1, 0, ..]) throw new InvalidDataException(); // precisa ser um ICO
        CreateSharedFolder();
        var target = Path.Combine(SharedFolder, FileUtil.Sha256(data)[..24] + ".ico");
        File.WriteAllBytes(target, data);
        using var k = Registry.LocalMachine.CreateSubKey(KeyPath(letter));
        k.SetValue("", target, RegistryValueKind.String);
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
