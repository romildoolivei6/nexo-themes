using Microsoft.Win32;
using NexoThemes.WindowsIntegration.Native;

namespace NexoThemes.WindowsIntegration;

/// <summary>
/// Documentos, Downloads, Imagens, Músicas, Vídeos e Área de Trabalho. Para elas, o Explorador ignora o ícone de desktop.ini
/// e usa o do item correspondente no Shell, que o usuário pode sobrepor em HKCU, como nos ícones do sistema.
/// </summary>
static class KnownFolders
{
    /// <param name="LocalId">Variante "local" da mesma pasta, usada pelo Windows quando a principal é sincronizada.</param>
    public sealed record Entry(string Slot, string Label, Guid Id, Guid? LocalId);

    public static readonly IReadOnlyList<Entry> All =
    [
        new("folder.documents", "Documentos", new("FDD39AD0-238F-46AF-ADB4-6C85480369C7"), new("f42ee2d3-909f-4907-8871-4c22fc0bf756")),
        new("folder.downloads", "Downloads", new("374DE290-123F-4565-9164-39C4925E467B"), new("7d83ee9b-2244-4e70-b1f5-5393042af1e4")),
        new("folder.pictures", "Imagens", new("33E28130-4E1E-4676-835A-98395C3BC3BB"), new("0ddd015d-b06c-45d5-8c4c-f59713854639")),
        new("folder.music", "Músicas", new("4BD8D571-6D19-48D3-BE97-422220080E43"), new("a0c69a99-21c8-4671-8703-7934162fcf1d")),
        new("folder.videos", "Vídeos", new("18989B1D-99B5-455B-841C-AB7C74E4DDFC"), new("35286a68-3c57-41a1-bbb1-0eae73d76c95")),
        new("folder.desktop", "Área de Trabalho", new("B4BFCC3A-DB2C-424C-B029-7FE99A87C641"), null),
    ];

    /// <summary>Pastas do perfil com ícone próprio no Windows; sem isto, ficariam amarelas no meio das demais.
    /// Favoritos (do antigo Internet Explorer) fica de fora: o Windows ignora tanto o desktop.ini quanto o Registro do usuário.</summary>
    public static readonly IReadOnlyList<Entry> Others =
    [
        new("folder.generic", "Contatos", new("56784854-C6CB-462B-8169-88E350ACB882"), null),
        new("folder.generic", "Links", new("BFB9D5E0-C6A9-404C-B2B2-AE6DB6AF4968"), null),
        new("folder.generic", "Jogos Salvos", new("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4"), null),
        new("folder.generic", "Pesquisas", new("7D1D3A04-DEBB-4115-95CF-2F29DA2920DA"), null),
        new("folder.generic", "Objetos 3D", new("31C0DD25-9439-4F12-BF41-7FF4EDA38722"), null),
        new("folder.generic", "Imagens da Câmera", new("AB5FB87B-7CE2-4F83-915D-550846C9537B"), null),
        new("folder.generic", "Imagens Salvas", new("3B193882-D3AD-4EAB-965A-69829D1FB59F"), null),
        new("folder.generic", "Capturas de tela", new("B7BEDE81-DF94-4682-A7D8-57A52620B86F"), null),
    ];

    public static Entry? ByPath(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(path);
        return All.Concat(Others).FirstOrDefault(e => Shell.KnownFolder(e.Id) is { } p && Path.TrimEndingDirectorySeparator(p).Equals(full, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Chaves de HKCU que definem o ícone da pasta no Shell.</summary>
    public static IReadOnlyList<string> IconKeys(Entry entry)
    {
        var ids = new List<string>();
        foreach (var id in new[] { entry.Id, entry.LocalId })
        {
            if (id is null) continue;
            using var k = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FolderDescriptions\{id:B}");
            // Ex.: shell:::{20D04FE0-...}\::{A8CDFF1C-...}: vale o último identificador.
            if (k?.GetValue("ParsingName") is string name && name.LastIndexOf('{') is var i and >= 0 && Guid.TryParse(name[i..], out var clsid))
            {
                // Contatos, Links e afins não têm item próprio no Shell; neles o desktop.ini já basta.
                using var c = Registry.ClassesRoot.OpenSubKey($@"CLSID\{clsid:B}\DefaultIcon");
                if (c is not null) ids.Add(clsid.ToString("B").ToUpperInvariant());
            }
        }
        if (entry.Slot == "folder.desktop" && ids.Count == 0) ids.Add("{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}");
        return [.. ids.Distinct().Select(c => $@"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\{c}\DefaultIcon")];
    }
}
