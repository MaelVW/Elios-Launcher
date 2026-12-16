using Avalonia.Controls;

namespace Elios.App;

public partial class MainWindow : Window
{
    readonly MainViewModel vm = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = vm;
        Opened += async (_, _) => await vm.InitAsync();
        Activated += (_, _) => vm.RefreshIfChanged();
    }
}
