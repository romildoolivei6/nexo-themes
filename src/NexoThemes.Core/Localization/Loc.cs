using System.Globalization;
using System.Text.Json;

namespace NexoThemes.Core.Localization;

/// <summary>
/// Tradução no estilo gettext: o texto em português é a própria chave.
/// Se faltar tradução, o português aparece, nunca um código interno.
/// </summary>
public static class Loc
{
    public const string Portuguese = "pt-BR";
    public const string English = "en-US";

    static Dictionary<string, string> _map = [];
    public static string Language { get; private set; } = Portuguese;

    public static void Use(string language)
    {
        Language = language == English ? English : Portuguese;
        _map = Language == Portuguese ? [] : Load(Language);
        var culture = CultureInfo.GetCultureInfo(Language);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
    }

    public static Dictionary<string, string> Load(string language)
    {
        using var s = typeof(Loc).Assembly.GetManifestResourceStream($"NexoThemes.Core.Localization.{language}.json");
        return s is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(s) ?? [];
    }

    public static string T(string text) => _map.TryGetValue(text, out var t) && t.Length > 0 ? t : text;
    public static string T(string text, params object?[] args) => string.Format(CultureInfo.CurrentCulture, T(text), args);
}
