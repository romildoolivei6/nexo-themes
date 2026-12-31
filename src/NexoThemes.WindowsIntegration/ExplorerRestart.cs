using System.Diagnostics;
using System.Runtime.InteropServices;
using NexoThemes.Core.Abstractions;

namespace NexoThemes.WindowsIntegration;

/// <summary>
/// Reinicia o Explorador, só quando o usuário aceita. O ícone padrão de pasta é lido uma vez, quando ele abre.
/// A prioridade é nunca deixar a pessoa sem área de trabalho: se o Windows não a trouxer de volta, este código abre.
/// </summary>
public static class ExplorerRestart
{
    const uint ExitExplorer = 0x5B4; // mesma mensagem do comando "Sair do Explorador" da barra de tarefas
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string cls, string? title);
    [DllImport("user32.dll")] static extern bool PostMessage(nint window, uint message, nint w, nint l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int process);

    static bool ShellIsUp => FindWindow("Shell_TrayWnd", null) != 0;

    /// <returns>Verdadeiro se a barra de tarefas voltou.</returns>
    public static bool Run(ILog log)
    {
        var folders = OpenFolders(log);
        var session = Process.GetCurrentProcess().SessionId;
        List<Process> Explorers() => [.. Process.GetProcessesByName("explorer").Where(p => p.SessionId == session)];

        var old = Explorers();
        var tray = FindWindow("Shell_TrayWnd", null);
        if (tray != 0) PostMessage(tray, ExitExplorer, 0, 0); // saída limpa: preserva a posição dos ícones
        Wait(() => old.All(Exited), 4000);
        foreach (var p in old.Where(p => !Exited(p)))
            try { p.Kill(); p.WaitForExit(3000); }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { log.Error("Encerrar Explorador", e); }

        // Depois de uma saída limpa o Windows não o reabre; depois de um encerramento forçado, sim. Vale o que vier primeiro.
        if (!Wait(() => ShellIsUp, 2500))
            for (var attempt = 0; attempt < 3 && !ShellIsUp; attempt++)
            {
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = true })?.Dispose();
                Wait(() => ShellIsUp, 8000);
            }
        foreach (var p in old) p.Dispose();
        var up = ShellIsUp;
        log.Info($"Explorador reiniciado: {(up ? "sim" : "não")}, {folders.Count} pastas a reabrir");
        if (up)
        {
            Thread.Sleep(800);
            foreach (var f in folders) Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { f }, UseShellExecute = true })?.Dispose();
        }
        return up;
    }

    static bool Exited(Process p)
    {
        try { return p.HasExited; }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    static bool Wait(Func<bool> done, int ms)
    {
        for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(100)) if (done()) return true;
        return done();
    }

    /// <summary>Pastas abertas agora, para reabrir depois.</summary>
    static List<string> OpenFolders(ILog log)
    {
        var list = new List<string>();
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
            foreach (dynamic window in shell.Windows())
            {
                string? url = window?.LocationURL;
                if (url is { Length: > 0 } && Uri.TryCreate(url, UriKind.Absolute, out var u) && u.IsFile && Directory.Exists(u.LocalPath)) list.Add(u.LocalPath);
            }
        }
        catch (Exception e) { log.Error("Lista de pastas abertas", e); }
        return [.. list.Distinct(StringComparer.OrdinalIgnoreCase).Take(12)];
    }
}
