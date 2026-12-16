using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Data.Converters;

namespace Elios.App;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        CommandManager.InvalidateRequerySuggested();
    }

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}

public sealed class RelayCommand : ICommand
{
    readonly Action<object?> run;
    readonly Func<object?, bool>? can;

    public RelayCommand(Action<object?> run, Func<object?, bool>? can = null)
    {
        this.run = run; this.can = can;
        if (can != null) CommandManager.RequerySuggested += (_, e) => CanExecuteChanged?.Invoke(this, e);
    }

    public RelayCommand(Action run, Func<bool>? can = null) : this(_ => run(), can == null ? null : _ => can()) { }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => can?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => run(parameter);
}

/// <summary>Sperrt Versalien leicht (schmale Abstände zwischen den Buchstaben), wie im Buchdruck.</summary>
public sealed class TrackConverter : IValueConverter
{
    public static readonly TrackConverter Instance = new();
    public static string Track(string s)
    {
        // Wortabstand: Halbgeviert (U+2002), zwischen Buchstaben: schmales Leerzeichen (U+2009)
        var sb = new System.Text.StringBuilder(s.Length * 2);
        for (int i = 0; i < s.Length; i++)
        {
            sb.Append(s[i] == ' ' ? "\u2002" : s[i].ToString());
            if (i < s.Length - 1 && s[i] != ' ' && s[i + 1] != ' ') sb.Append('\u2009');
        }
        return sb.ToString();
    }
    public object? Convert(object? value, Type t, object? p, CultureInfo c) => value is string s && s.Length > 0 ? Track(s) : value ?? "";
    public object? ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class ThisDeviceConverter : IValueConverter
{
    public static readonly ThisDeviceConverter Instance = new();
    public object? Convert(object? value, Type t, object? p, CultureInfo c) => value is true ? "  ·  dieses Gerät" : "";
    public object? ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class ZeroConverter : IValueConverter
{
    public static readonly ZeroConverter Instance = new();
    public object? Convert(object? value, Type t, object? p, CultureInfo c) => value is 0;
    public object? ConvertBack(object? value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}
