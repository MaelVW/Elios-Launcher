using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Elios.App;

public partial class MainWindow : Window
{
    readonly MainViewModel vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += async (_, _) => await vm.InitAsync();
        Activated += (_, _) => vm.RefreshIfChanged();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Dunkle Titelleiste in den Farben von Elios (Windows 11; ältere Windows ignorieren das).
        var hwnd = new WindowInteropHelper(this).Handle;
        int on = 1, caption = 0x000D0A0B, text = 0x00CEDFE9, border = 0x002A3D4A;
        DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
        DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
