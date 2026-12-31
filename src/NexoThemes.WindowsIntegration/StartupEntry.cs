using Microsoft.Win32;

namespace NexoThemes.WindowsIntegration;

/// <summary>Abertura opcional junto com o Windows (HKCU\...\Run). Desligada por padrão.</summary>
public static class StartupEntry
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "NexoThemes";

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string;
        }
    }

    public static void Set(bool enabled)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) k.SetValue(Name, $"\"{Environment.ProcessPath}\"", RegistryValueKind.String);
        else k.DeleteValue(Name, throwOnMissingValue: false);
    }
}
