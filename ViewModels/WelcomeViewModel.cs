using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GymMate.ViewModels;

public partial class WelcomeViewModel : ObservableObject
{
    private readonly Action _openLogin;
    private readonly Action _openRegister;

    public WelcomeViewModel(Action openLogin, Action openRegister)
    {
        _openLogin = openLogin;
        _openRegister = openRegister;
    }

    [RelayCommand] private void Login() => _openLogin();
    [RelayCommand] private void Register() => _openRegister();
}
