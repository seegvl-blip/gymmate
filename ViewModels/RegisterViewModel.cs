using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;
using Microsoft.Win32;

namespace GymMate.ViewModels;

public partial class RegisterViewModel : ObservableObject
{
    private readonly Action<UserAccount> _onSuccess;
    private readonly Action _back;
    private readonly Action _goLogin;

    public RegisterViewModel(Action<UserAccount> onSuccess, Action back, Action goLogin)
    {
        _onSuccess = onSuccess;
        _back = back;
        _goLogin = goLogin;
    }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _age = "25";
    [ObservableProperty] private string _city = "Москва";
    [ObservableProperty] private string _gym = "World Class, Тверская";
    [ObservableProperty] private string _error = "";

    // ── Роль при регистрации ───────────────────────────────────────────────
    [ObservableProperty] private bool _isTraineeRegistration = true;
    [ObservableProperty] private bool _isTrainerRegistration;
    [ObservableProperty] private string _registerButtonText = "Зарегистрироваться";

    // ── Анкета тренера ─────────────────────────────────────────────────────
    [ObservableProperty] private string _draftSpecialization = TrainerSpecializations.All[0];
    [ObservableProperty] private string _draftExperience = "1";
    [ObservableProperty] private string _draftTrainerAbout = "";
    [ObservableProperty] private bool _hasDocuments;

    public IReadOnlyList<string> Cities => CityCatalog.Popular;
    public IReadOnlyList<string> Specializations => TrainerSpecializations.All;
    public ObservableCollection<DocumentItemViewModel> Documents { get; } = new();

    partial void OnIsTrainerRegistrationChanged(bool value)
    {
        IsTraineeRegistration = !value;
        RegisterButtonText = value
            ? "Зарегистрироваться как тренер"
            : "Зарегистрироваться";
    }

    [RelayCommand]
    private void AttachDocuments()
    {
        Error = "";

        var dialog = new OpenFileDialog
        {
            Title = "Документы тренера",
            Filter = "Документы (*.pdf;*.jpg;*.jpeg;*.png;*.doc;*.docx)|*.pdf;*.jpg;*.jpeg;*.png;*.doc;*.docx|Все файлы (*.*)|*.*",
            Multiselect = true
        };

        if (dialog.ShowDialog() != true) return;

        foreach (var path in dialog.FileNames)
        {
            if (Documents.Any(document =>
                    string.Equals(document.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                continue;

            if (Documents.Count >= 10)
            {
                Error = "Можно прикрепить не больше 10 документов.";
                break;
            }

            var validationError = DocumentStorage.Validate(new[] { path });
            if (validationError is not null)
            {
                Error = validationError;
                continue;
            }

            Documents.Add(new DocumentItemViewModel(
                Path.GetFileName(path), path, canRemove: true, RemoveDocument));
        }

        UpdateDocumentsState();
    }

    private void RemoveDocument(DocumentItemViewModel document)
    {
        Documents.Remove(document);
        UpdateDocumentsState();
    }

    private void UpdateDocumentsState() => HasDocuments = Documents.Count > 0;

    [RelayCommand]
    private void Register()
    {
        Error = "";

        if (Name.Trim().Length < 2)
        {
            Error = "Имя должно содержать хотя бы 2 символа.";
            return;
        }

        if (!Email.Contains('@') || !Email.Contains('.'))
        {
            Error = "Введите корректный email.";
            return;
        }

        if (!int.TryParse(Age.Trim(), out var age) || age is < 14 or > 99)
        {
            Error = "Возраст должен быть числом от 14 до 99.";
            return;
        }

        if (string.IsNullOrWhiteSpace(City))
        {
            Error = "Выберите город из списка.";
            return;
        }

        if (string.IsNullOrWhiteSpace(Password) || Password.Length < 6)
        {
            Error = "Пароль должен быть не короче 6 символов.";
            return;
        }

        TrainerApplicationDraft? trainer = null;
        if (IsTrainerRegistration)
        {
            if (string.IsNullOrWhiteSpace(DraftSpecialization))
            {
                Error = "Выберите специализацию.";
                return;
            }

            if (!int.TryParse(DraftExperience.Trim(), out var experience) ||
                experience is < 0 or > 60)
            {
                Error = "Опыт должен быть числом от 0 до 60 лет.";
                return;
            }

            var about = DraftTrainerAbout.Trim();
            if (about.Length < 20)
            {
                Error = "Расскажите о себе подробнее — хотя бы 20 символов.";
                return;
            }

            if (Documents.Count == 0)
            {
                Error = "Прикрепите хотя бы один документ: сертификат, награду или диплом.";
                return;
            }

            var documentError = DocumentStorage.Validate(
                Documents.Select(document => document.FilePath));
            if (documentError is not null)
            {
                Error = documentError;
                return;
            }

            trainer = new TrainerApplicationDraft
            {
                Specialization = DraftSpecialization,
                ExperienceYears = experience,
                About = about,
                DocumentPaths = Documents.Select(document => document.FilePath).ToList()
            };
        }

        var result = DatabaseService.Instance.Register(
            Name, Email, Password, age, City, Gym, trainer);

        if (!result.Success || result.User is null)
        {
            Error = result.Error ?? "Не удалось создать аккаунт.";
            return;
        }

        Password = "";
        _onSuccess(result.User);
    }

    [RelayCommand] private void GoLogin() => _goLogin();
    [RelayCommand] private void Back() => _back();

    public void Reset()
    {
        Name = "";
        Email = "";
        Password = "";
        Age = "25";
        City = "Москва";
        Gym = "World Class, Тверская";
        Error = "";
        IsTrainerRegistration = false;
        IsTraineeRegistration = true;
        DraftSpecialization = TrainerSpecializations.All[0];
        DraftExperience = "1";
        DraftTrainerAbout = "";
        Documents.Clear();
        HasDocuments = false;
        RegisterButtonText = "Зарегистрироваться";
    }
}
