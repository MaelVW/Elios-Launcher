using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace Elios.App;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }
}

public sealed class RelayCommand(Action<object?> run, Func<object?, bool>? can = null) : ICommand
{
    public RelayCommand(Action run, Func<bool>? can = null) : this(_ => run(), can == null ? null : _ => can()) { }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => can?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => run(parameter);
}

public sealed class InvertVisConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class NotConverter : IValueConverter
{
    public static readonly NotConverter Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) => value is not true;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => value is not true;
}

public sealed class AllTrueVisConverter : IMultiValueConverter
{
    public static readonly AllTrueVisConverter Instance = new();
    public object Convert(object[] values, Type t, object p, CultureInfo c) => values.All(v => v is true) ? Visibility.Visible : Visibility.Collapsed;
    public object[] ConvertBack(object value, Type[] t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Sperrt Versalien leicht (schmale Abstände zwischen den Buchstaben), wie im Buchdruck.</summary>
public sealed class TrackConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        if (value is not string s || s.Length == 0) return value ?? "";
        var sb = new System.Text.StringBuilder(s.Length * 2);
        for (int i = 0; i < s.Length; i++)
        {
            sb.Append(s[i] == ' ' ? " " : s[i].ToString());
            if (i < s.Length - 1 && s[i] != ' ' && s[i + 1] != ' ') sb.Append(' ');
        }
        return sb.ToString();
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class ThisDeviceConverter : IValueConverter
{
    public static readonly ThisDeviceConverter Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) => value is true ? "  ·  dieses Gerät" : "";
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Bild aus einer Adresse laden (Parameter: Breite in Pixeln zum Verkleinern).</summary>
public sealed class UrlImageConverter : IValueConverter
{
    public static readonly UrlImageConverter Instance = new();
    public object? Convert(object value, Type t, object p, CultureInfo c)
    {
        if (value is not string url || url.Length == 0) return null;
        try
        {
            var bi = new System.Windows.Media.Imaging.BitmapImage();
            bi.BeginInit();
            bi.UriSource = new Uri(url);
            bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            if (p is string w && int.TryParse(w, out var width)) bi.DecodePixelWidth = width;
            bi.EndInit();
            return bi;
        }
        catch { return null; }
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class ZeroVisConverter : IValueConverter
{
    public static readonly ZeroVisConverter Instance = new();
    public object Convert(object value, Type t, object p, CultureInfo c) => value is 0 ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
