using Avalonia.Controls;

namespace Elios.App;

public partial class AccountView : UserControl
{
    public AccountView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is AccountViewModel vm) vm.ClearPassword += () => Pw.Text = "";
        };
    }
}
