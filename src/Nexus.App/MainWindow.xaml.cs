using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Nexus.App;

public partial class MainWindow : Window
{
    readonly MainViewModel vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = vm;
        vm.LogLines.CollectionChanged += (_, e) => { if (e.Action == NotifyCollectionChangedAction.Add) LogScroll.ScrollToEnd(); };
        Loaded += async (_, _) => await vm.InitAsync();
        Activated += (_, _) => vm.RefreshIfChanged();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Dunkle Titelleiste in den Farben von Nexus (Windows 11; ältere Windows ignorieren das).
        var hwnd = new WindowInteropHelper(this).Handle;
        int on = 1, caption = 0x001C150F, text = 0x00E2D6C9, border = 0x00382C1F;
        DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int));
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
        DwmSetWindowAttribute(hwnd, 34, ref border, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
