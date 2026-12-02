using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly Action<UserAccount> _onSuccess;
    private readonly Action _back;
    private readonly Action _goRegister;

    public LoginViewModel(Action<UserAccount> onSuccess, Action back, Action goRegister)
    {
        _onSuccess = onSuccess;
        _back = back;
        _goRegister = goRegister;
    }

    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _error = "";

    [RelayCommand]
    private void Login()
    {
        Error = "";

        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrEmpty(Password))
        {
            Error = "Введите email и пароль.";
            return;
        }

        var result = DatabaseService.Instance.Login(Email, Password);
        if (!result.Success || result.User is null)
        {
            Error = result.Error ?? "Не удалось войти.";
            return;
        }

        Password = "";
        _onSuccess(result.User);
    }

    [RelayCommand] private void GoRegister() => _goRegister();
    [RelayCommand] private void Back() => _back();

    public void Reset()
    {
        Email = "";
        Password = "";
        Error = "";
    }
}
