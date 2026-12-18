using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Peritum.Policy.App.ViewModels;

public abstract class Notify : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class Relay : ICommand
{
    private readonly Action<object?> _run;
    private readonly Func<object?, bool>? _can;

    public Relay(Action run, Func<bool>? can = null)
    {
        _run = _ => run();
        _can = can is null ? null : _ => can();
    }

    public Relay(Action<object?> run, Func<object?, bool>? can = null)
    {
        _run = run;
        _can = can;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _can?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _run(parameter);

    public void Raise() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
