namespace NexoThemes.Core.Models;

public enum AppTheme { System, Light, Dark }

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.System;
    public string Language { get; set; } = "pt-BR";
    /// <summary>Pasta da biblioteca escolhida pelo usuário; nula usa o local padrão.</summary>
    public string? LibraryPath { get; set; }
    public bool DrivesForAllUsers { get; set; }
    public string? AppliedThemeId { get; set; }
    public string? AppliedThemeName { get; set; }
    public double WindowWidth { get; set; } = 1240;
    public double WindowHeight { get; set; } = 800;
    public bool WindowMaximized { get; set; }
}
