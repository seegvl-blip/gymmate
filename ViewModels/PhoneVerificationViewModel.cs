using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class PhoneVerificationViewModel : ObservableObject
{
    private readonly Action<UserAccount> _onVerified;
    private UserAccount? _user;

    public PhoneVerificationViewModel(Action<UserAccount> onVerified) => _onVerified = onVerified;

    [ObservableProperty] private bool _isOpen;
    [ObservableProperty] private int _step = 1;
    [ObservableProperty] private string _phone = "";
    [ObservableProperty] private string _code = "";
    [ObservableProperty] private string _maskedPhone = "";
    [ObservableProperty] private string _demoCode = "";
    [ObservableProperty] private string _error = "";

    public bool IsPhoneStep => Step == 1;
    public bool IsCodeStep => Step == 2;
    public bool IsDoneStep => Step == 3;
    public bool HasDemoCode => !string.IsNullOrWhiteSpace(DemoCode);
    public string PrimaryButtonText => Step switch
    {
        1 => "Получить код",
        2 => "Подтвердить",
        _ => "Готово"
    };

    public void Open(UserAccount user)
    {
        _user = user;
        Error = "";
        Code = "";
        DemoCode = "";
        MaskedPhone = "";
        Step = user.PhoneVerified ? 3 : 1;
        Phone = string.IsNullOrWhiteSpace(user.Phone) ? "+7 " : user.Phone;
        IsOpen = true;
    }

    [RelayCommand]
    private void Back()
    {
        if (Step == 2)
        {
            Step = 1;
            Code = "";
            Error = "";
            DemoCode = "";
            return;
        }

        IsOpen = false;
    }

    [RelayCommand]
    private void Primary()
    {
        switch (Step)
        {
            case 1:
                RequestCode();
                break;
            case 2:
                ConfirmCode();
                break;
            default:
                IsOpen = false;
                break;
        }
    }

    private void RequestCode()
    {
        Error = "";

        if (_user is null)
            return;

        var result = DatabaseService.Instance.StartPhoneVerification(_user.Id, Phone);
        if (!result.Success)
        {
            Error = result.Error ?? "Не удалось отправить код.";
            return;
        }

        MaskedPhone = result.MaskedPhone ?? "";
        DemoCode = result.Code ?? "";
        Code = "";
        Step = 2;
    }

    private void ConfirmCode()
    {
        Error = "";

        if (_user is null)
            return;

        if (Code.Length != 4)
        {
            Error = "Введите все 4 цифры из СМС.";
            return;
        }

        var result = DatabaseService.Instance.ConfirmPhoneVerification(_user.Id, Code);
        if (!result.Success)
        {
            Error = result.Error ?? "Не удалось подтвердить номер.";
            return;
        }

        var fresh = DatabaseService.Instance.GetUser(_user.Id);
        if (fresh is not null)
        {
            _user.Phone = fresh.Phone;
            _user.PhoneVerified = fresh.PhoneVerified;
        }
        else
        {
            _user.PhoneVerified = true;
        }

        DemoCode = "";
        Error = "";
        Step = 3;
        _onVerified(_user);
    }

    partial void OnStepChanged(int value)
    {
        OnPropertyChanged(nameof(IsPhoneStep));
        OnPropertyChanged(nameof(IsCodeStep));
        OnPropertyChanged(nameof(IsDoneStep));
        OnPropertyChanged(nameof(PrimaryButtonText));
    }

    partial void OnDemoCodeChanged(string value) => OnPropertyChanged(nameof(HasDemoCode));
}
