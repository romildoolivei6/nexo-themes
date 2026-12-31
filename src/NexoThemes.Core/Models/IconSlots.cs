using NexoThemes.Core.Localization;

namespace NexoThemes.Core.Models;

public enum IconCategory { Folder, Drive, System, Other }

public sealed record IconSlot(string Id, string Label, IconCategory Category);

/// <summary>Posições de ícone que um tema pode preencher.</summary>
public static class IconSlots
{
    public static readonly IReadOnlyList<IconSlot> All =
    [
        new("folder.generic", "Pasta", IconCategory.Folder),
        new("folder.documents", "Documentos", IconCategory.Folder),
        new("folder.downloads", "Downloads", IconCategory.Folder),
        new("folder.pictures", "Imagens", IconCategory.Folder),
        new("folder.music", "Músicas", IconCategory.Folder),
        new("folder.videos", "Vídeos", IconCategory.Folder),
        new("folder.desktop", "Área de Trabalho", IconCategory.Folder),
        new("folder.projects", "Projetos", IconCategory.Folder),
        new("folder.work", "Trabalho", IconCategory.Folder),
        new("drive.system", "Disco do Windows", IconCategory.Drive),
        new("drive.ssd", "SSD", IconCategory.Drive),
        new("drive.hdd", "HD", IconCategory.Drive),
        new("drive.external", "Unidade externa", IconCategory.Drive),
        new("drive.usb", "Pendrive", IconCategory.Drive),
        new("drive.network", "Unidade de rede", IconCategory.Drive),
        new("system.thispc", "Este Computador", IconCategory.System),
        new("system.recycle.empty", "Lixeira vazia", IconCategory.System),
        new("system.recycle.full", "Lixeira cheia", IconCategory.System),
        new("system.network", "Rede", IconCategory.System),
        new("system.userfiles", "Arquivos do usuário", IconCategory.System),
        new("system.home", "Início do Explorador", IconCategory.System),
        new("system.gallery", "Galeria", IconCategory.System),
        new("system.cloud", "OneDrive e outras nuvens", IconCategory.System),
    ];

    /// <summary>Posições que não existiam no 1.0; pacotes que as usam pedem a versão 1.1.</summary>
    public static readonly IReadOnlySet<string> AddedIn11 = new HashSet<string> { "system.home", "system.gallery", "system.cloud" };

    static readonly Dictionary<string, IconSlot> ById = All.ToDictionary(s => s.Id);
    public static bool Exists(string id) => ById.ContainsKey(id);
    public static string LabelOf(string id) => ById.TryGetValue(id, out var s) ? Loc.T(s.Label) : id;
}

/// <summary>Papéis de cursor reconhecidos pelo Windows, na ordem usada nas Propriedades do Mouse.</summary>
public static class CursorRoles
{
    public static readonly IReadOnlyList<(string Id, string Label)> All =
    [
        ("Arrow", "Seleção normal"), ("Help", "Seleção de ajuda"), ("AppStarting", "Trabalhando em segundo plano"),
        ("Wait", "Ocupado"), ("Crosshair", "Seleção de precisão"), ("IBeam", "Seleção de texto"),
        ("NWPen", "Manuscrito"), ("No", "Indisponível"), ("SizeNS", "Redimensionar na vertical"),
        ("SizeWE", "Redimensionar na horizontal"), ("SizeNWSE", "Redimensionar na diagonal 1"),
        ("SizeNESW", "Redimensionar na diagonal 2"), ("SizeAll", "Mover"), ("UpArrow", "Seleção alternativa"),
        ("Hand", "Seleção de vínculo"), ("Pin", "Seleção de local"), ("Person", "Seleção de pessoa"),
    ];
    static readonly Dictionary<string, string> Labels = All.ToDictionary(r => r.Id, r => r.Label);
    public static bool Exists(string id) => Labels.ContainsKey(id);
    public static string LabelOf(string id) => Labels.TryGetValue(id, out var l) ? Loc.T(l) : id;
}
