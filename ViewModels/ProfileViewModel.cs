using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;
using Microsoft.Win32;

namespace GymMate.ViewModels;

public partial class ProfileViewModel : ObservableObject
{
    private readonly Action<UserAccount> _onUpdated;
    private UserAccount _user = new();
    private TrainerApplication? _application;

    public ProfileViewModel(Action<UserAccount> onUpdated) => _onUpdated = onUpdated;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private int _age;
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _city = "";
    [ObservableProperty] private string _gym = "";
    [ObservableProperty] private string _goal = "";
    [ObservableProperty] private string _level = "";
    [ObservableProperty] private string _bio = "";
    [ObservableProperty] private string _schedule = "";
    [ObservableProperty] private string _memberSinceText = "";
    [ObservableProperty] private string _avatarPath = "";

    [ObservableProperty] private string _phone = "";
    [ObservableProperty] private bool _isPhoneVerified;

    [ObservableProperty] private int _workoutsCount;
    [ObservableProperty] private int _partnersCount;
    [ObservableProperty] private int _daysCount;
    [ObservableProperty] private int _streakWeeks;
    [ObservableProperty] private bool _canEditAvatar = true;

    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string _draftName = "";
    [ObservableProperty] private string _draftAge = "25";
    [ObservableProperty] private string _draftCity = "";
    [ObservableProperty] private string _draftGym = "";
    [ObservableProperty] private string _draftGoal = "";
    [ObservableProperty] private string _draftLevel = "";
    [ObservableProperty] private string _draftBio = "";
    [ObservableProperty] private string _draftSchedule = "";
    [ObservableProperty] private string _draftAvatarPath = "";
    [ObservableProperty] private string _editError = "";

    // ── Роль ───────────────────────────────────────────────────────────────
    [ObservableProperty] private string _roleLabel = "";
    [ObservableProperty] private string _roleDescription = "";
    [ObservableProperty] private bool _isTraineeRole;
    [ObservableProperty] private bool _isTrainerRole;
    [ObservableProperty] private bool _isManagerRole;
    [ObservableProperty] private bool _isAdminRole;
    [ObservableProperty] private bool _isStaffRole;
    [ObservableProperty] private bool _showTrainerCta;
    [ObservableProperty] private string _trainerCtaText = "";
    [ObservableProperty] private bool _hasTrainerApplication;
    [ObservableProperty] private bool _isTrainerApplicationPending;
    [ObservableProperty] private bool _isTrainerApplicationRejected;
    [ObservableProperty] private bool _isTrainerApplicationApproved;
    [ObservableProperty] private bool _showTrainerApproved;
    [ObservableProperty] private string _trainerApplicationComment = "";
    [ObservableProperty] private bool _hasTrainerNotice;
    [ObservableProperty] private string _trainerNotice = "";

    // ── Анкета тренера ─────────────────────────────────────────────────────
    [ObservableProperty] private bool _isTrainerFormOpen;
    [ObservableProperty] private string _draftSpecialization = "";
    [ObservableProperty] private string _draftExperience = "1";
    [ObservableProperty] private string _draftTrainerAbout = "";
    [ObservableProperty] private string _trainerFormError = "";
    [ObservableProperty] private bool _hasTrainerDocuments;
    [ObservableProperty] private bool _hasNewTrainerDocuments;
    [ObservableProperty] private bool _hasAnyTrainerDocuments;
    [ObservableProperty] private string _trainerDocumentsCaption = "";

    // ── Поддержка ──────────────────────────────────────────────────────────
    [ObservableProperty] private string _supportSubject = "";
    [ObservableProperty] private string _supportMessage = "";
    [ObservableProperty] private string _supportError = "";
    [ObservableProperty] private bool _hasSupportError;
    [ObservableProperty] private string _supportNotice = "";
    [ObservableProperty] private bool _hasSupportNotice;
    [ObservableProperty] private bool _hasSupportRequests;
    [ObservableProperty] private string _supportCaption = "Обращений пока нет";

    public ObservableCollection<Achievement> Achievements { get; } = new();
    public ObservableCollection<DocumentItemViewModel> TrainerDocuments { get; } = new();
    public ObservableCollection<DocumentItemViewModel> NewTrainerDocuments { get; } = new();
    public ObservableCollection<SupportRequestItemViewModel> SupportRequests { get; } = new();
    public ObservableCollection<string> Cities { get; } = new(CityCatalog.Popular);
    public IReadOnlyList<string> Specializations => TrainerSpecializations.All;

    public string Initial => _user.Initial;
    public string Title => $"{Name}, {Age}";
    public string WorkoutsCaption =>
        TimeAgo.Plural(WorkoutsCount, "тренировка", "тренировки", "тренировок");
    public string PartnersCaption =>
        TimeAgo.Plural(PartnersCount, "напарник", "напарника", "напарников");
    public string DaysCaption =>
        $"{TimeAgo.Plural(DaysCount, "день", "дня", "дней")} в GymMate";
    public string StreakText =>
        $"{StreakWeeks} {TimeAgo.Plural(StreakWeeks, "неделя", "недели", "недель")} серии";
    public string StreakCaption => StreakWeeks == 0
        ? "Отметьтесь в зале — и серия начнётся"
        : "Недели подряд без пропусков";
    public string LocationLine => string.IsNullOrWhiteSpace(City) ? Gym : $"{City} · {Gym}";
    public string GoalLevel => $"{Goal} · {Level}";
    public string PhoneDisplay => string.IsNullOrWhiteSpace(Phone) ? "Не указан" : Phone;
    public string PhoneStatusText => IsPhoneVerified
        ? "Номер подтверждён — в профиле есть значок доверия."
        : "Подтвердите номер телефона, чтобы получить значок доверия.";
    public string AboutText => string.IsNullOrWhiteSpace(Bio)
        ? "Пока без описания — расскажите о себе в редактировании профиля."
        : Bio;

    public void Load(UserAccount user)
    {
        _user = user;

        // Роль могла измениться менеджером (одобрение анкеты) — подхватываем
        // актуальное значение из базы, чтобы профиль не показывал устаревшую роль.
        var fresh = DatabaseService.Instance.GetUser(user.Id);
        if (fresh is not null && !string.Equals(fresh.Role, user.Role, StringComparison.Ordinal))
        {
            user.Role = fresh.Role;
            user.RoleChosen = fresh.RoleChosen;
            _onUpdated(user);
        }

        IsEditing = false;
        IsTrainerFormOpen = false;
        EditError = "";
        TrainerFormError = "";
        HasTrainerNotice = false;
        TrainerNotice = "";
        HasSupportNotice = false;
        SupportNotice = "";
        SetSupportError("");
        SupportSubject = "";
        SupportMessage = "";
        Name = user.Name;
        Age = user.Age;
        Email = user.Email;
        City = user.City;
        EnsureCity(user.City);
        Gym = user.Gym;
        Goal = user.Goal;
        Level = user.Level;
        Bio = user.Bio;
        Schedule = user.Schedule;
        AvatarPath = user.AvatarPath;
        DraftAvatarPath = user.AvatarPath;
        CanEditAvatar = !user.IsStaff;
        Phone = user.Phone;
        IsPhoneVerified = user.PhoneVerified;
        MemberSinceText = $"В GymMate с {TimeAgo.Date(user.JoinedAt)}";

        _application = DatabaseService.Instance.GetTrainerApplication(user.Id);
        RefreshRoleState();
        RefreshTrainerDocuments();
        ClearNewTrainerDocuments();
        LoadSupportRequests();

        var stats = DatabaseService.Instance.GetProfileStats(user.Id);
        WorkoutsCount = stats.Workouts;
        PartnersCount = stats.Partners;
        DaysCount = stats.Days;
        StreakWeeks = stats.StreakWeeks;

        Achievements.Clear();
        Achievements.Add(new Achievement
        {
            Title = "Первый шаг",
            Description = "Первая отметка в зале",
            Glyph = "\uE73E",
            IsUnlocked = stats.Workouts >= 1
        });
        Achievements.Add(new Achievement
        {
            Title = "Семь тренировок",
            Description = "Семь отметок в зале",
            Glyph = "\uE734",
            IsUnlocked = stats.Workouts >= 7
        });
        Achievements.Add(new Achievement
        {
            Title = "Командный игрок",
            Description = "Первый напарник по тренировкам",
            Glyph = "\uE716",
            IsUnlocked = stats.Partners >= 1
        });
        Achievements.Add(new Achievement
        {
            Title = "Верность залу",
            Description = "Больше 30 дней с GymMate",
            Glyph = "\uE823",
            IsUnlocked = stats.Days >= 30
        });

        OnPropertyChanged(nameof(Initial));
    }

    private void RefreshRoleState()
    {
        RoleLabel = _user.RoleLabel;
        RoleDescription = _user.RoleDescription;
        IsTraineeRole = _user.IsTrainee;
        IsTrainerRole = _user.IsTrainer;
        IsManagerRole = _user.IsManager;
        IsAdminRole = _user.IsAdmin;
        IsStaffRole = _user.IsStaff;
        ShowTrainerCta = _user.IsTrainee;
        HasTrainerApplication = _application is not null;
        IsTrainerApplicationPending = _application?.IsPending == true;
        IsTrainerApplicationRejected = _application?.IsRejected == true;
        IsTrainerApplicationApproved = _application?.IsApproved == true;
        ShowTrainerApproved = _user.IsTrainee && _application?.IsApproved == true;
        TrainerApplicationComment = _application?.ReviewComment ?? "";
        TrainerCtaText = _application?.Status switch
        {
            TrainerApplicationStatus.Approved => "Активировать роль тренера",
            TrainerApplicationStatus.Pending => "Изменить анкету",
            TrainerApplicationStatus.Rejected => "Отправить анкету повторно",
            _ => "Стать тренером"
        };
    }

    private void RefreshTrainerDocuments()
    {
        TrainerDocuments.Clear();

        if (_application is not null)
        {
            foreach (var document in _application.Documents)
                TrainerDocuments.Add(new DocumentItemViewModel(document.FileName, document.FilePath));
        }

        HasTrainerDocuments = TrainerDocuments.Count > 0;
        UpdateTrainerDocumentsState();
    }

    private void ClearNewTrainerDocuments()
    {
        NewTrainerDocuments.Clear();
        HasNewTrainerDocuments = false;
        UpdateTrainerDocumentsState();
    }

    private void UpdateTrainerDocumentsState()
    {
        var total = TrainerDocuments.Count + NewTrainerDocuments.Count;
        HasAnyTrainerDocuments = total > 0;
        TrainerDocumentsCaption = total == 0
            ? "Документы не прикреплены"
            : $"{total} {TimeAgo.Plural(total, "документ", "документа", "документов")}";
    }

    [RelayCommand]
    private void AttachTrainerDocuments()
    {
        TrainerFormError = "";

        var dialog = new OpenFileDialog
        {
            Title = "Документы для анкеты тренера",
            Filter = "Документы (*.pdf;*.jpg;*.jpeg;*.png;*.doc;*.docx)|*.pdf;*.jpg;*.jpeg;*.png;*.doc;*.docx|Все файлы (*.*)|*.*",
            Multiselect = true
        };

        if (dialog.ShowDialog() != true) return;

        foreach (var path in dialog.FileNames)
        {
            if (TrainerDocuments.Any(document =>
                    string.Equals(document.FilePath, path, StringComparison.OrdinalIgnoreCase)) ||
                NewTrainerDocuments.Any(document =>
                    string.Equals(document.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                continue;

            if (TrainerDocuments.Count + NewTrainerDocuments.Count >= 10)
            {
                TrainerFormError = "Можно прикрепить не больше 10 документов.";
                break;
            }

            var validationError = DocumentStorage.Validate(new[] { path });
            if (validationError is not null)
            {
                TrainerFormError = validationError;
                continue;
            }

            NewTrainerDocuments.Add(new DocumentItemViewModel(
                Path.GetFileName(path), path, canRemove: true, RemoveNewTrainerDocument));
        }

        HasNewTrainerDocuments = NewTrainerDocuments.Count > 0;
        UpdateTrainerDocumentsState();
    }

    private void RemoveNewTrainerDocument(DocumentItemViewModel document)
    {
        NewTrainerDocuments.Remove(document);
        HasNewTrainerDocuments = NewTrainerDocuments.Count > 0;
        UpdateTrainerDocumentsState();
    }

    private void LoadSupportRequests()
    {
        SupportRequests.Clear();

        foreach (var request in DatabaseService.Instance.GetSupportRequests(_user.Id))
            SupportRequests.Add(new SupportRequestItemViewModel(request));

        HasSupportRequests = SupportRequests.Count > 0;
        var open = SupportRequests.Count(request => request.IsOpen);
        SupportCaption = SupportRequests.Count == 0
            ? "Обращений пока нет"
            : open > 0
                ? $"{open} {TimeAgo.Plural(open, "обращение", "обращения", "обращений")} ждёт ответа"
                : "Все обращения обработаны";
    }

    private void SetSupportError(string error)
    {
        SupportError = error;
        HasSupportError = !string.IsNullOrWhiteSpace(error);
    }

    [RelayCommand]
    private void SendSupportRequest()
    {
        SetSupportError("");
        HasSupportNotice = false;

        var subject = SupportSubject.Trim();
        var message = SupportMessage.Trim();

        if (subject.Length < 3)
        {
            SetSupportError("Укажите тему обращения — хотя бы 3 символа.");
            return;
        }

        if (message.Length < 10)
        {
            SetSupportError("Опишите вопрос подробнее — хотя бы 10 символов.");
            return;
        }

        if (!DatabaseService.Instance.CreateSupportRequest(_user.Id, subject, message))
        {
            SetSupportError("Не удалось отправить обращение. Попробуйте ещё раз.");
            return;
        }

        SupportSubject = "";
        SupportMessage = "";
        LoadSupportRequests();
        SupportNotice = "Обращение отправлено. Ответ менеджера появится здесь.";
        HasSupportNotice = true;
    }

    private void EnsureCity(string city)
    {
        if (!string.IsNullOrWhiteSpace(city) && !Cities.Contains(city))
            Cities.Add(city);
    }

    [RelayCommand]
    private void BeginEdit()
    {
        IsTrainerFormOpen = false;
        DraftName = Name;
        DraftAge = Age.ToString();
        EnsureCity(City);
        DraftCity = City;
        DraftGym = Gym;
        DraftGoal = Goal;
        DraftLevel = Level;
        DraftBio = Bio;
        DraftSchedule = Schedule;
        DraftAvatarPath = AvatarPath;
        EditError = "";
        IsEditing = true;
    }

    [RelayCommand]
    private void ChooseAvatar()
    {
        EditError = "";

        var dialog = new OpenFileDialog
        {
            Title = "Фото профиля",
            Filter = "Изображения (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
        };

        if (dialog.ShowDialog() != true) return;

        var error = AvatarStorage.Validate(dialog.FileName);
        if (error is not null)
        {
            EditError = error;
            return;
        }

        DraftAvatarPath = dialog.FileName;
    }

    [RelayCommand]
    private void ResetAvatar()
    {
        DraftAvatarPath = AvatarCatalog.DefaultFor(_user.Id, _user.Name);
        EditError = "";
    }

    [RelayCommand]
    private void CancelEdit()
    {
        EditError = "";
        DraftAvatarPath = AvatarPath;
        IsEditing = false;
    }

    [RelayCommand]
    private void Save()
    {
        EditError = "";

        var name = DraftName.Trim();
        if (name.Length < 2)
        {
            EditError = "Имя должно содержать хотя бы 2 символа.";
            return;
        }

        if (!int.TryParse(DraftAge.Trim(), out var age) || age is < 14 or > 99)
        {
            EditError = "Возраст должен быть числом от 14 до 99.";
            return;
        }

        if (string.IsNullOrWhiteSpace(DraftGym))
        {
            EditError = "Укажите зал, в котором тренируетесь.";
            return;
        }

        if (string.IsNullOrWhiteSpace(DraftCity))
        {
            EditError = "Выберите город из списка.";
            return;
        }

        var oldAvatarPath = _user.AvatarPath;
        var newAvatarPath = DraftAvatarPath;
        if (!string.Equals(oldAvatarPath, newAvatarPath, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(newAvatarPath) &&
                !AvatarCatalog.IsBundled(newAvatarPath) &&
                !AvatarStorage.IsManaged(newAvatarPath))
            {
                var saved = AvatarStorage.SaveUserAvatar(_user.Id, newAvatarPath);
                if (saved is null)
                {
                    EditError = "Не удалось сохранить фото. Попробуйте выбрать другой файл.";
                    return;
                }

                newAvatarPath = saved;
            }

            _user.AvatarPath = newAvatarPath;
            AvatarStorage.DeleteManaged(oldAvatarPath);
        }

        _user.Name = name;
        _user.Age = age;
        _user.City = DraftCity.Trim();
        _user.Gym = DraftGym.Trim();
        _user.Goal = string.IsNullOrWhiteSpace(DraftGoal) ? "Сила" : DraftGoal.Trim();
        _user.Level = string.IsNullOrWhiteSpace(DraftLevel) ? "Средний уровень" : DraftLevel.Trim();
        _user.Bio = DraftBio.Trim();
        _user.Schedule = string.IsNullOrWhiteSpace(DraftSchedule)
            ? "Пн, Ср, Пт · вечер"
            : DraftSchedule.Trim();

        DatabaseService.Instance.UpdateProfile(_user);
        Load(_user);
        IsEditing = false;
        _onUpdated(_user);
    }

    // ── Смена роли ─────────────────────────────────────────────────────────

    [RelayCommand]
    private void SelectTraineeRole()
    {
        if (_user.IsStaff || _user.IsTrainee) return;

        DatabaseService.Instance.SetRole(_user.Id, UserRoles.Trainee);
        _user.Role = UserRoles.Trainee;
        RefreshRoleState();
        _onUpdated(_user);
    }

    [RelayCommand]
    private void SelectTrainerRole()
    {
        if (_user.IsStaff || _user.IsTrainer) return;

        if (_application?.IsApproved == true)
            ActivateTrainer();
        else
            OpenTrainerForm();
    }

    [RelayCommand]
    private void TrainerCta()
    {
        if (_user.IsStaff || _user.IsTrainer) return;

        if (_application?.IsApproved == true)
            ActivateTrainer();
        else
            OpenTrainerForm();
    }

    private void ActivateTrainer()
    {
        DatabaseService.Instance.SetRole(_user.Id, UserRoles.Trainer);
        _user.Role = UserRoles.Trainer;
        RefreshRoleState();
        _onUpdated(_user);
    }

    [RelayCommand]
    private void OpenTrainerForm()
    {
        if (_user.IsStaff) return;

        DraftSpecialization = _application is not null &&
                              Specializations.Contains(_application.Specialization)
            ? _application.Specialization
            : Specializations[0];
        DraftExperience = Math.Max(0, _application?.ExperienceYears ?? 1).ToString();
        DraftTrainerAbout = _application?.About ?? "";
        TrainerFormError = "";
        HasTrainerNotice = false;
        RefreshTrainerDocuments();
        ClearNewTrainerDocuments();
        IsEditing = false;
        IsTrainerFormOpen = true;
    }

    [RelayCommand]
    private void CancelTrainerForm()
    {
        TrainerFormError = "";
        IsTrainerFormOpen = false;
    }

    [RelayCommand]
    private void SubmitTrainerApplication()
    {
        TrainerFormError = "";

        if (string.IsNullOrWhiteSpace(DraftSpecialization))
        {
            TrainerFormError = "Выберите специализацию.";
            return;
        }

        if (!int.TryParse(DraftExperience.Trim(), out var experience) || experience is < 0 or > 60)
        {
            TrainerFormError = "Опыт должен быть числом от 0 до 60 лет.";
            return;
        }

        var about = DraftTrainerAbout.Trim();
        if (about.Length < 20)
        {
            TrainerFormError = "Расскажите о себе подробнее — хотя бы 20 символов.";
            return;
        }

        var newPaths = NewTrainerDocuments
            .Select(document => document.FilePath)
            .ToList();

        if (newPaths.Count == 0 && !HasTrainerDocuments)
        {
            TrainerFormError = "Прикрепите хотя бы один документ: сертификат, награду или диплом.";
            return;
        }

        if (newPaths.Count > 0)
        {
            var documentError = DocumentStorage.Validate(newPaths);
            if (documentError is not null)
            {
                TrainerFormError = documentError;
                return;
            }
        }

        if (!DatabaseService.Instance.SubmitTrainerApplication(
                _user.Id, DraftSpecialization, experience, about,
                newPaths.Count > 0 ? newPaths : null))
        {
            TrainerFormError = "Не удалось отправить анкету. Попробуйте ещё раз.";
            return;
        }

        _application = DatabaseService.Instance.GetTrainerApplication(_user.Id);
        IsTrainerFormOpen = false;
        ClearNewTrainerDocuments();
        RefreshTrainerDocuments();
        RefreshRoleState();
        TrainerNotice = "Анкета отправлена на проверку. Менеджер рассмотрит её и активирует роль тренера.";
        HasTrainerNotice = true;
    }

    partial void OnNameChanged(string value)
    {
        OnPropertyChanged(nameof(Initial));
        OnPropertyChanged(nameof(Title));
    }

    partial void OnAgeChanged(int value) => OnPropertyChanged(nameof(Title));
    partial void OnWorkoutsCountChanged(int value) => OnPropertyChanged(nameof(WorkoutsCaption));
    partial void OnPartnersCountChanged(int value) => OnPropertyChanged(nameof(PartnersCaption));
    partial void OnDaysCountChanged(int value) => OnPropertyChanged(nameof(DaysCaption));
    partial void OnStreakWeeksChanged(int value)
    {
        OnPropertyChanged(nameof(StreakText));
        OnPropertyChanged(nameof(StreakCaption));
    }
    partial void OnCityChanged(string value) => OnPropertyChanged(nameof(LocationLine));
    partial void OnGymChanged(string value) => OnPropertyChanged(nameof(LocationLine));
    partial void OnGoalChanged(string value) => OnPropertyChanged(nameof(GoalLevel));
    partial void OnLevelChanged(string value) => OnPropertyChanged(nameof(GoalLevel));
    partial void OnBioChanged(string value) => OnPropertyChanged(nameof(AboutText));
    partial void OnPhoneChanged(string value) => OnPropertyChanged(nameof(PhoneDisplay));
    partial void OnIsPhoneVerifiedChanged(bool value) => OnPropertyChanged(nameof(PhoneStatusText));
}
