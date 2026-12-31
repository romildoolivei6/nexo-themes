using System.Runtime.InteropServices;
using Microsoft.Win32;
using NexoThemes.Core.Abstractions;
using NexoThemes.Core.Common;
using NexoThemes.Core.Localization;
using NexoThemes.Core.Models;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration.Providers;

/// <summary>
/// Tema claro/escuro, cor de destaque e transparência. O Windows não oferece API pública para isso;
/// o aplicativo grava as mesmas preferências do usuário que a tela Configurações → Personalização → Cores grava.
/// </summary>
public sealed class AppearanceProvider : IChangeProvider
{
    public const string Key = "colors";
    const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    const string Dwm = @"Software\Microsoft\Windows\DWM";
    const string Accent = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    const string Desktop = @"Control Panel\Desktop";

    static readonly (string, string)[] Values =
    [
        (Personalize, "AppsUseLightTheme"), (Personalize, "SystemUsesLightTheme"), (Personalize, "EnableTransparency"), (Personalize, "ColorPrevalence"),
        (Dwm, "AccentColor"), (Dwm, "ColorizationColor"), (Dwm, "ColorizationAfterglow"), (Dwm, "ColorPrevalence"),
        (Accent, "AccentColorMenu"), (Accent, "StartColorMenu"), (Accent, "AccentPalette"),
        (Desktop, "AutoColorization"),
    ];

    public string Kind => ChangeKinds.Appearance;
    public string Capture(string key) => Json.Write(RegistrySnapshot.Read(Registry.CurrentUser, Values));

    public static AppearanceSettings Read()
    {
        using var p = Registry.CurrentUser.OpenSubKey(Personalize);
        using var d = Registry.CurrentUser.OpenSubKey(Dwm);
        static int? Int(RegistryKey? k, string name) => k?.GetValue(name) as int?;
        return new()
        {
            Apps = Int(p, "AppsUseLightTheme") == 0 ? AppearanceMode.Dark : AppearanceMode.Light,
            System = Int(p, "SystemUsesLightTheme") == 0 ? AppearanceMode.Dark : AppearanceMode.Light,
            Transparency = Int(p, "EnableTransparency") != 0,
            AccentOnTaskbar = Int(p, "ColorPrevalence") == 1,
            AccentOnTitleBars = Int(d, "ColorPrevalence") == 1,
            Accent = Int(d, "AccentColor") is { } c ? Rgb.FromAbgr(unchecked((uint)c)) : Rgb.Parse("#0078D4"),
        };
    }

    /// <summary>Os oito tons da paleta de destaque, do mais claro ao mais escuro, mais a cor complementar.</summary>
    public static byte[] BuildPalette(Rgb accent)
    {
        Rgb[] tones =
        [
            accent.Lighten(0.65), accent.Lighten(0.45), accent.Lighten(0.22), accent,
            accent.Darken(0.22), accent.Darken(0.42), accent.Darken(0.62), Rgb.FromHsl(accent.ToHsl().H + 180, 0.75, 0.45),
        ];
        return [.. tones.SelectMany((c, i) => new byte[] { c.R, c.G, c.B, (byte)(i == 7 ? 0 : 0xFF) })];
    }

    public static bool IsHighContrast()
    {
        var hc = new NativeMethods.HIGHCONTRAST { Size = Marshal.SizeOf<NativeMethods.HIGHCONTRAST>() };
        return NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETHIGHCONTRAST, (uint)hc.Size, ref hc, 0) && (hc.Flags & 1) != 0;
    }

    public void Apply(string key, string desired)
    {
        if (IsHighContrast()) throw new NexoException(Loc.T("O tema de contraste do Windows está ativo. Desative-o para mudar as cores."));
        var a = Json.Read<AppearanceSettings>(desired);
        using (var p = Registry.CurrentUser.CreateSubKey(Personalize))
        {
            if (a.Apps is { } apps) p.SetValue("AppsUseLightTheme", apps == AppearanceMode.Light ? 1 : 0, RegistryValueKind.DWord);
            if (a.System is { } sys) p.SetValue("SystemUsesLightTheme", sys == AppearanceMode.Light ? 1 : 0, RegistryValueKind.DWord);
            if (a.Transparency is { } t) p.SetValue("EnableTransparency", t ? 1 : 0, RegistryValueKind.DWord);
            if (a.AccentOnTaskbar is { } tb) p.SetValue("ColorPrevalence", tb ? 1 : 0, RegistryValueKind.DWord);
        }
        using (var d = Registry.CurrentUser.CreateSubKey(Dwm))
        {
            if (a.AccentOnTitleBars is { } title) d.SetValue("ColorPrevalence", title ? 1 : 0, RegistryValueKind.DWord);
            if (a.Accent is { } c)
            {
                d.SetValue("AccentColor", unchecked((int)c.ToAbgr()), RegistryValueKind.DWord);
                d.SetValue("ColorizationColor", unchecked((int)c.ToArgb(0xC4)), RegistryValueKind.DWord);
                d.SetValue("ColorizationAfterglow", unchecked((int)c.ToArgb(0xC4)), RegistryValueKind.DWord);
            }
        }
        if (a.Accent is { } accent)
        {
            using var e = Registry.CurrentUser.CreateSubKey(Accent);
            e.SetValue("AccentPalette", BuildPalette(accent), RegistryValueKind.Binary);
            e.SetValue("AccentColorMenu", unchecked((int)accent.ToAbgr()), RegistryValueKind.DWord);
            e.SetValue("StartColorMenu", unchecked((int)accent.Darken(0.22).ToAbgr()), RegistryValueKind.DWord);
            using var desk = Registry.CurrentUser.CreateSubKey(Desktop);
            // Sem isto, o Windows trocaria a cor de novo na próxima mudança de papel de parede.
            desk.SetValue("AutoColorization", 0, RegistryValueKind.DWord);
        }
    }

    public RestoreOutcome Restore(string key, string original, string? applied, bool force)
    {
        var before = Json.Read<RegistrySnapshot>(original);
        var after = applied is null ? null : Json.Read<RegistrySnapshot>(applied);
        var now = RegistrySnapshot.Read(Registry.CurrentUser, Values);
        // A cor de destaque são vários valores que o próprio Windows mantém em sincronia. Vale a cor em si:
        // se ela mudou por fora, o grupo inteiro fica; se não mudou, o grupo inteiro volta.
        static bool IsAccent(RegistryItem i) => i.Key == Accent || i.Key == Desktop || i.Key == Dwm && i.Name != "ColorPrevalence";
        var keepAccent = !force && after is not null && now.Find(Dwm, "AccentColor")?.Data != after.Find(Dwm, "AccentColor")?.Data;
        var kept = new RegistrySnapshot([.. before.Items.Where(i => !IsAccent(i))]).Restore(Registry.CurrentUser, after, force);
        if (keepAccent) kept++;
        else new RegistrySnapshot([.. before.Items.Where(IsAccent)]).Restore(Registry.CurrentUser, after, force: true);
        return kept > 0 ? RestoreOutcome.KeptExternalChange : RestoreOutcome.Restored;
    }

    public void NotifyShell(IReadOnlyCollection<string> keys)
    {
        Shell.BroadcastSetting("ImmersiveColorSet");
        Shell.BroadcastSetting("WindowsThemeElement");
    }
}
