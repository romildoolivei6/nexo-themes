using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace NexoThemes.UI.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    protected void RaiseAll() => PropertyChanged?.Invoke(this, new(null));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}

/// <summary>Comando síncrono ou assíncrono. Enquanto executa, fica desabilitado; erros vão para o aviso da janela.</summary>
public sealed class Command(Func<object?, Task> execute, Func<object?, bool>? canExecute = null) : ICommand
{
    /// <summary>Destino único dos erros não tratados em comandos.</summary>
    public static Action<Exception> OnError { get; set; } = _ => { };
    /// <summary>Religa os comandos ao CommandManager do WPF sem que os ViewModels dependam dele.</summary>
    public static event EventHandler? RequerySuggested;
    public static void Requery() => RequerySuggested?.Invoke(null, EventArgs.Empty);

    bool _running;

    public Command(Action execute, Func<bool>? can = null) : this(_ => { execute(); return Task.CompletedTask; }, can is null ? null : _ => can()) { }
    public Command(Func<Task> execute, Func<bool>? can = null) : this(_ => execute(), can is null ? null : _ => can()) { }
    public static Command Of<T>(Action<T> execute, Func<T, bool>? can = null) =>
        new(p => { if (p is T t) execute(t); return Task.CompletedTask; }, p => p is T t && (can?.Invoke(t) ?? true));
    public static Command Of<T>(Func<T, Task> execute, Func<T, bool>? can = null) =>
        new(p => p is T t ? execute(t) : Task.CompletedTask, p => p is T t && (can?.Invoke(t) ?? true));

    public event EventHandler? CanExecuteChanged
    {
        add => RequerySuggested += value;
        remove => RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => !_running && (canExecute?.Invoke(parameter) ?? true);

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter)) return;
        _running = true;
        Requery();
        try { await execute(parameter); }
        catch (Exception e) { OnError(e); }
        finally { _running = false; Requery(); }
    }
}

public abstract class PageViewModel : ObservableObject
{
    public abstract string Title { get; }
    /// <summary>Chamado sempre que a página é exibida.</summary>
    public virtual Task ActivateAsync() => Task.CompletedTask;
}

/// <summary>Item de uma caixa de seleção, com o texto já traduzido.</summary>
public sealed record Option<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
