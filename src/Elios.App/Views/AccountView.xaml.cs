using System.Windows;
using System.Windows.Controls;

namespace Elios.App;

public partial class AccountView : UserControl
{
    public AccountView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.NewValue is AccountViewModel vm) vm.ClearPassword += () => Pw.Clear();
        };
    }

    void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is AccountViewModel vm)
        {
            vm.Password = Pw.Password;
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        }
    }
}
