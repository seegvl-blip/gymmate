using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GymMate.ViewModels;

namespace GymMate.Views;

public partial class RegisterView : UserControl
{
    public RegisterView() => InitializeComponent();

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (DataContext is RegisterViewModel vm)
            vm.Password = ((PasswordBox)sender).Password;
    }

    private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not RegisterViewModel vm) return;
        if (vm.RegisterCommand.CanExecute(null))
            vm.RegisterCommand.Execute(null);
    }
}
