using System.Runtime.InteropServices;
using Microsoft.Win32;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration.Providers;

/// <summary>Base para ícones definidos por valores <c>DefaultIcon</c> no Registro.</summary>
public abstract class RegistryIconProvider : IChangeProvider
{
    public abstract string Kind { get; }
    protected abstract RegistryKey Root { get; }
    protected abstract IEnumerable<(string Key, string Name)> Values(string key);
    public abstract void Apply(string key, string desired);

    public string Capture(string key) => Json.Write(RegistrySnapshot.Read(Root, Values(key)));

    public virtual RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        var kept = Json.Read<RegistrySnapshot>(original).Restore(Root, applied is null ? null : Json.Read<RegistrySnapshot>(applied), force);
        return kept > 0 ? RestoreOutcome.KeptExternalChange : RestoreOutcome.Restored;
    }

    public virtual void NotifyShell(IReadOnlyCollection<string> keys) => Shell.NotifyIconsChanged();

    protected static string Existing(string icon) => File.Exists(icon) ? icon
        : throw new NexoException(Loc.T("O ícone escolhido não foi encontrado."));
}

/// <summary>Ícone de unidade para o usuário atual, sem administrador.</summary>
public sealed class DriveIconProvider : RegistryIconProvider
{
    public override string Kind => ChangeKinds.Drive;
    protected override RegistryKey Root => Registry.CurrentUser;

    public static string Letter(string key) => key.Length == 1 && char.IsAsciiLetter(key[0]) ? key.ToUpperInvariant()
        : throw new NexoException(Loc.T("Letra de unidade inválida."));
    static string KeyPath(string key) => $@"Software\Classes\Applications\Explorer.exe\Drives\{Letter(key)}\DefaultIcon";

    protected override IEnumerable<(string, string)> Values(string key) => [(KeyPath(key), "")];

    public override void Apply(string key, string desired)
    {
        var icon = Existing(Json.Read<IconRequest>(desired).Icon);
        using var k = Registry.CurrentUser.CreateSubKey(KeyPath(key));
        k.SetValue("", icon, RegistryValueKind.String);
    }

    public override void NotifyShell(IReadOnlyCollection<string> keys)
    {
        foreach (var k in keys) Shell.NotifyItem(k + ":\\");
        Shell.NotifyIconsChanged();
    }
}

/// <summary>Este Computador, Lixeira, Rede e Arquivos do usuário: os mesmos valores usados por "Configurações de ícones da área de trabalho".</summary>
public sealed class SystemIconProvider : RegistryIconProvider
{
    public const string ThisPc = "thispc", Recycle = "recycle", Network = "network", UserFiles = "userfiles", Home = "home", Gallery = "gallery";
    /// <summary>Prefixo dos itens de nuvem: "cloud:{CLSID}".</summary>
    public const string CloudPrefix = "cloud:";
    const string NameSpace = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace";
    public static readonly IReadOnlyDictionary<string, string> Clsids = new Dictionary<string, string>
    {
        [ThisPc] = "{20D04FE0-3AEA-1069-A2D8-08002B30309D}",
        [Recycle] = "{645FF040-5081-101B-9F08-00AA002F954E}",
        [Network] = "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}",
        [UserFiles] = "{59031a47-3f72-44a7-89c5-5595fe6b30ee}",
        [Home] = "{f874310e-b6b7-47dc-bc84-b9e6b38f5903}",
        [Gallery] = "{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}",
    };

    public static string? ClsidOf(string key) => Clsids.TryGetValue(key, out var id) ? id
        : key.StartsWith(CloudPrefix, StringComparison.Ordinal) && Guid.TryParseExact(key[CloudPrefix.Length..], "B", out var g) ? g.ToString("B") : null;

    /// <summary>Início e Galeria só existem no Windows 11.</summary>
    public static bool IsPresent(string key)
    {
        if (ClsidOf(key) is not { } id) return false;
        using var k = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id}");
        return k is not null;
    }

    /// <summary>
    /// Nuvens registradas pelo usuário na barra lateral. São reconhecidas pela pasta sincronizada que declaram,
    /// então OneDrive pessoal, da empresa e outros serviços entram sem depender do nome.
    /// </summary>
    public static IReadOnlyList<CloudItem> CloudItems()
    {
        var list = new List<CloudItem>();
        using var root = Registry.CurrentUser.OpenSubKey(NameSpace);
        foreach (var name in root?.GetSubKeyNames() ?? [])
        {
            if (!Guid.TryParseExact(name, "B", out var id) || Clsids.Values.Any(c => Guid.Parse(c) == id)) continue;
            using var bag = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id:B}\Instance\InitPropertyBag");
            if (bag?.GetValue("TargetFolderPath") is null && bag?.GetValue("TargetKnownFolder") is null) continue;
            using var item = root!.OpenSubKey(name);
            using var cls = Registry.ClassesRoot.OpenSubKey($@"CLSID\{id:B}");
            var label = item?.GetValue("") as string is { Length: > 0 } a ? a : cls?.GetValue("") as string is { Length: > 0 } b ? b : "OneDrive";
            list.Add(new(CloudPrefix + id.ToString("B"), label));
        }
        return list;
    }

    public override string Kind => ChangeKinds.System;
    protected override RegistryKey Root => Registry.CurrentUser;
    static string KeyPath(string key) => ClsidOf(key) is { } id
        ? $@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{id}\DefaultIcon"
        : throw new NexoException(Loc.T("Ícone do sistema desconhecido."));

    protected override IEnumerable<(string, string)> Values(string key) => key == Recycle
        ? [(KeyPath(key), ""), (KeyPath(key), "empty"), (KeyPath(key), "full")]
        : [(KeyPath(key), "")];

    public override void Apply(string key, string desired)
    {
        var icons = Json.Read<SystemIconRequest>(desired).Icons;
        using var k = Registry.CurrentUser.CreateSubKey(KeyPath(key));
        foreach (var (name, icon) in icons)
        {
            if (key == Recycle ? name is not ("empty" or "full") : name != "") throw new NexoException(Loc.T("Ícone do sistema desconhecido."));
            // O ",0" é necessário para a Lixeira alternar entre vazia e cheia.
            k.SetValue(name, Existing(icon) + ",0", RegistryValueKind.ExpandString);
        }
        if (key != Recycle) return;
        // O valor padrão espelha o estado atual da Lixeira.
        if (k.GetValue(IsRecycleBinEmpty() ? "empty" : "full", null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string current)
            k.SetValue("", current, RegistryValueKind.ExpandString);
    }

    /// <summary>O Windows alterna o valor padrão da Lixeira sozinho, então ele não conta como mudança externa.</summary>
    public override RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        if (key != Recycle || force || applied is null) return base.Restore(key, original, applied, force);
        var path = KeyPath(key);
        var current = RegistrySnapshot.Read(Root, Values(key));
        var after = Json.Read<RegistrySnapshot>(applied);
        var patched = after.Items.Select(i => i.Name == "" ? current.Find(path, "")! : i).ToList();
        return base.Restore(key, original, Json.Write(new RegistrySnapshot(patched)), false);
    }

    public static bool IsRecycleBinEmpty()
    {
        var info = new NativeMethods.SHQUERYRBINFO { Size = Marshal.SizeOf<NativeMethods.SHQUERYRBINFO>() };
        return NativeMethods.SHQueryRecycleBin(null, ref info) != 0 || info.Items == 0;
    }
}
