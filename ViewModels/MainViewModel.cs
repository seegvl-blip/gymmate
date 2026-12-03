using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly WelcomeViewModel _welcome;
    private readonly LoginViewModel _login;
    private readonly RegisterViewModel _register;
    private readonly FeedViewModel _feed;
    private readonly ChatsViewModel _chats;
    private readonly ChatViewModel _chat;
    private readonly PartnerProfileViewModel _partnerProfile;
    private readonly RequestsViewModel _requests = new();
    private readonly CalendarViewModel _calendar = new();
    private readonly ManagerViewModel _manager = new();
    private readonly AdminViewModel _admin = new();
    private readonly ProfileViewModel _profile;

    public WorkoutAssignmentViewModel WorkoutAssignment { get; }
    public PhoneVerificationViewModel PhoneVerification { get; }

    public MainViewModel()
    {
        InitializeStorage();

        _isDark = ThemeService.LoadSavedDark();
        ThemeService.Apply(_isDark, persist: false);

        WorkoutAssignment = new WorkoutAssignmentViewModel(OnWorkoutAssigned);
        PhoneVerification = new PhoneVerificationViewModel(OnPhoneVerified);
        _welcome = new WelcomeViewModel(ShowLogin, ShowRegister);
        _login = new LoginViewModel(CompleteAuth, ShowWelcome, ShowRegister);
        _register = new RegisterViewModel(CompleteAuth, ShowWelcome, ShowLogin);
        _profile = new ProfileViewModel(OnProfileUpdated);
        _chats = new ChatsViewModel(OpenChat);
        _partnerProfile = new PartnerProfileViewModel(OpenChat, ShowChats);
        _chat = new ChatViewModel(ShowChats, ShowChats, OpenPartnerProfile);
        _feed = new FeedViewModel(OpenChat);

        _profile.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ProfileViewModel.IsEditing))
                UpdateSettingsButton();
        };

        Current = _welcome;
    }

    /// <summary>
    /// На компьютере с SQL Server приложение работает с прежней базой.
    /// Если сервер не запущен или схему не удалось подготовить, молча
    /// переключаемся на встроенную SQLite-базу, чтобы архив запускался
    /// на любом компьютере без дополнительной настройки.
    /// </summary>
    private static void InitializeStorage()
    {
        try
        {
            DatabaseService.Instance.Initialize();
        }
        catch (Exception ex) when (!DatabaseService.IsPortable)
        {
            LogStorageFallback(ex);
            DatabaseService.UsePortableFallback();
        }
    }

    private static void LogStorageFallback(Exception ex)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GymMate");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "database-fallback.log"), ex.ToString());
        }
        catch
        {
            // Переключение на SQLite не должно зависеть от записи журнала.
        }
    }

    [ObservableProperty] private object? _current;
    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private bool _isSettingsOpen;
    [ObservableProperty] private bool _isDark;
    [ObservableProperty] private bool _notificationsEnabled = true;
    [ObservableProperty] private bool _isFeedTab = true;
    [ObservableProperty] private bool _isRequestsTab;
    [ObservableProperty] private bool _isChatsTab;
    [ObservableProperty] private bool _isCalendarTab;
    [ObservableProperty] private bool _isManagerTab;
    [ObservableProperty] private bool _isAdminTab;
    [ObservableProperty] private bool _isProfileTab;
    [ObservableProperty] private bool _showSettingsButton;
    [ObservableProperty] private bool _isManager;
    [ObservableProperty] private bool _isAdmin;
    [ObservableProperty] private bool _isRolePickerOpen;

    [ObservableProperty] private string _userName = "";
    [ObservableProperty] private string _userEmail = "";
    [ObservableProperty] private string _userInitial = "?";
    [ObservableProperty] private string _userAvatarPath = "";
    [ObservableProperty] private string _userRoleLabel = "";

    [ObservableProperty] private bool _hasBlockedUsers;
    [ObservableProperty] private string _blockedCountText = "0";

    public UserAccount? CurrentUser { get; private set; }
    public ObservableCollection<BlockedUserItemViewModel> BlockedUsers { get; } = new();

    public bool ShowUserSettings => IsLoggedIn && !IsAdmin;
    public bool ShowAdminSettings => IsLoggedIn && IsAdmin;

    // ── Навигация ──────────────────────────────────────────────────────────

    [RelayCommand]
    private void GoFeed()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        _feed.Load(CurrentUser);
        SelectTab(feed: true);
        Current = _feed;
    }

    [RelayCommand]
    private void GoRequests()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        _requests.Load(CurrentUser.Id);
        SelectTab(requests: true);
        Current = _requests;
    }

    [RelayCommand]
    private void GoChats()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        ShowChats();
    }

    private void ShowChats()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        _chats.Load(CurrentUser.Id);
        SelectTab(chats: true);
        Current = _chats;
    }

    private void OpenChat(int partnerId)
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;

        if (_chat.Load(CurrentUser.Id, partnerId))
        {
            SelectTab(chats: true);
            Current = _chat;
        }
        else
        {
            ShowChats();
        }
    }

    private void OpenPartnerProfile(int partnerId)
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;

        if (_partnerProfile.Load(CurrentUser.Id, partnerId))
        {
            SelectTab(chats: true);
            Current = _partnerProfile;
        }
    }

    [RelayCommand]
    private void GoCalendar()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        _calendar.Load(CurrentUser);
        SelectTab(calendar: true);
        Current = _calendar;
    }

    [RelayCommand]
    private void OpenWorkoutAssignment()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        WorkoutAssignment.Open(CurrentUser);
    }

    [RelayCommand]
    private void OpenPhoneVerification()
    {
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        PhoneVerification.Open(CurrentUser);
    }

    private void OnWorkoutAssigned(string message)
    {
        if (CurrentUser is null) return;

        _calendar.Load(CurrentUser);
        _calendar.ShowAssignmentNotice(message);
        Current = _calendar;
    }

    private void OnPhoneVerified(UserAccount user)
    {
        CurrentUser = user;
        _profile.Load(user);
    }

    [RelayCommand]
    private void GoManager()
    {
        if (!IsLoggedIn || CurrentUser is null || !IsManager) return;
        _manager.Load(CurrentUser.Id);
        SelectTab(manager: true);
        Current = _manager;
    }

    [RelayCommand]
    private void GoAdmin()
    {
        if (!IsLoggedIn || CurrentUser is null || !IsAdmin) return;
        _admin.Load(CurrentUser.Id);
        SelectTab(admin: true);
        Current = _admin;
    }

    [RelayCommand]
    private void GoProfile()
    {
        // У администратора нет личного профиля — только панель управления.
        if (!IsLoggedIn || CurrentUser is null || IsAdmin) return;
        _profile.Load(CurrentUser);
        SelectTab(profile: true);
        Current = _profile;
    }

    [RelayCommand]
    private void GoProfileEdit()
    {
        if (IsAdmin) return;
        GoProfile();
        if (IsProfileTab)
            _profile.BeginEditCommand.Execute(null);
    }

    private void SelectTab(bool feed = false, bool requests = false, bool chats = false,
        bool calendar = false, bool manager = false, bool admin = false, bool profile = false)
    {
        IsFeedTab = feed;
        IsRequestsTab = requests;
        IsChatsTab = chats;
        IsCalendarTab = calendar;
        IsManagerTab = manager;
        IsAdminTab = admin;
        IsProfileTab = profile;
    }

    // ── Вход и регистрация ─────────────────────────────────────────────────

    private void ShowWelcome()
    {
        IsLoggedIn = false;
        Current = _welcome;
    }

    private void ShowLogin()
    {
        _login.Reset();
        IsLoggedIn = false;
        Current = _login;
    }

    private void ShowRegister()
    {
        _register.Reset();
        IsLoggedIn = false;
        Current = _register;
    }

    private void CompleteAuth(UserAccount user)
    {
        CurrentUser = user;
        UserName = user.Name;
        UserEmail = user.Email;
        UserInitial = user.Initial;
        UserAvatarPath = user.AvatarPath;
        UserRoleLabel = user.RoleLabel;
        IsManager = user.IsManager;
        IsAdmin = user.IsAdmin;

        var settings = DatabaseService.Instance.GetSettings(user.Id);
        IsDark = settings.IsDark;
        NotificationsEnabled = settings.NotificationsEnabled;

        IsLoggedIn = true;
        IsRolePickerOpen = !user.RoleChosen && !user.IsStaff;

        if (IsAdmin)
        {
            // Администратору доступна только панель управления: не загружаем
            // пользовательские разделы и профиль.
            GoAdmin();
            return;
        }

        _feed.Load(user);
        _profile.Load(user);
        _requests.Load(user.Id);
        _chats.Load(user.Id);
        _calendar.Load(user);
        LoadBlockedUsers();

        if (IsManager)
            GoManager();
        else
            GoFeed();
    }

    // ── Выбор роли после регистрации ───────────────────────────────────────

    [RelayCommand]
    private void ChooseTraineeRole()
    {
        if (CurrentUser is null || IsAdmin) return;

        DatabaseService.Instance.SetRole(CurrentUser.Id, UserRoles.Trainee);
        CurrentUser.Role = UserRoles.Trainee;
        CurrentUser.RoleChosen = true;
        UserRoleLabel = CurrentUser.RoleLabel;
        IsManager = false;
        IsRolePickerOpen = false;
    }

    [RelayCommand]
    private void ChooseTrainerRole()
    {
        if (CurrentUser is null || IsAdmin) return;

        // Роль тренера активируется только после одобрения анкеты,
        // поэтому сейчас фиксируем выбор и открываем форму анкеты.
        DatabaseService.Instance.SetRoleChosen(CurrentUser.Id);
        CurrentUser.RoleChosen = true;
        IsRolePickerOpen = false;

        GoProfile();
        _profile.OpenTrainerFormCommand.Execute(null);
    }

    [RelayCommand]
    private void Logout()
    {
        CurrentUser = null;
        IsLoggedIn = false;
        IsSettingsOpen = false;
        IsRolePickerOpen = false;
        IsManager = false;
        IsAdmin = false;
        IsManagerTab = false;
        IsAdminTab = false;
        UserName = "";
        UserEmail = "";
        UserInitial = "?";
        UserAvatarPath = "";
        UserRoleLabel = "";
        BlockedUsers.Clear();
        HasBlockedUsers = false;
        BlockedCountText = "0";

        _login.Reset();
        _register.Reset();
        SelectTab(feed: true);
        Current = _welcome;
    }

    private void OnProfileUpdated(UserAccount user)
    {
        CurrentUser = user;
        UserName = user.Name;
        UserEmail = user.Email;
        UserInitial = user.Initial;
        UserAvatarPath = user.AvatarPath;
        UserRoleLabel = user.RoleLabel;
        IsManager = user.IsManager;
        IsAdmin = user.IsAdmin;
        _feed.Load(user);
        _calendar.Load(user);
    }

    // ── Настройки ──────────────────────────────────────────────────────────

    [RelayCommand]
    private void OpenSettings()
    {
        if (!IsAdmin)
            LoadBlockedUsers();
        IsSettingsOpen = true;
    }

    [RelayCommand] private void CloseSettings() => IsSettingsOpen = false;

    private void LoadBlockedUsers()
    {
        BlockedUsers.Clear();

        if (CurrentUser is null)
        {
            HasBlockedUsers = false;
            BlockedCountText = "0";
            return;
        }

        foreach (var info in DatabaseService.Instance.GetBlockedUsers(CurrentUser.Id))
            BlockedUsers.Add(new BlockedUserItemViewModel(info, UnblockUser));

        HasBlockedUsers = BlockedUsers.Count > 0;
        BlockedCountText = BlockedUsers.Count.ToString();
    }

    private void UnblockUser(int userId)
    {
        if (CurrentUser is null) return;

        DatabaseService.Instance.UnblockUser(CurrentUser.Id, userId);
        LoadBlockedUsers();
        _feed.Reload();
        _chats.Load(CurrentUser.Id);
    }

    partial void OnCurrentChanged(object? value) => UpdateSettingsButton();

    partial void OnIsLoggedInChanged(bool value)
    {
        UpdateSettingsButton();
        OnPropertyChanged(nameof(ShowUserSettings));
        OnPropertyChanged(nameof(ShowAdminSettings));
    }

    partial void OnIsAdminChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowUserSettings));
        OnPropertyChanged(nameof(ShowAdminSettings));

        if (value && ReferenceEquals(Current, _profile))
            GoAdmin();
    }

    private void UpdateSettingsButton() =>
        ShowSettingsButton = IsLoggedIn
                             && Current is not ChatViewModel
                             && Current is not PartnerProfileViewModel
                             && !(ReferenceEquals(Current, _profile) && _profile.IsEditing);

    partial void OnIsDarkChanged(bool value)
    {
        ThemeService.Apply(value);
        SaveSettings();
    }

    partial void OnNotificationsEnabledChanged(bool value) => SaveSettings();

    private void SaveSettings()
    {
        if (CurrentUser is null) return;
        DatabaseService.Instance.SaveSettings(CurrentUser.Id, IsDark, NotificationsEnabled);
    }
}
