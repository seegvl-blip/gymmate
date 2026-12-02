using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class FeedViewModel : ObservableObject
{
    private readonly Action<int> _openChat;
    private UserAccount? _user;
    private List<Buddy> _all = new();
    private string _filter = "all";
    private bool _suspendFilters;

    [ObservableProperty] private string _greeting = "Привет!";
    [ObservableProperty] private string _gym = "";
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private string _checkInTitle = "Ты в зале?";
    [ObservableProperty] private string _checkInStatus = "";
    [ObservableProperty] private string _emptyText = "В вашем зале пока никого нет.";
    [ObservableProperty] private bool _isCheckedIn;
    [ObservableProperty] private bool _hasFeed;
    [ObservableProperty] private int _onlineCount;
    [ObservableProperty] private bool _isAllFilter = true;
    [ObservableProperty] private bool _isOnlineFilter;
    [ObservableProperty] private bool _isLookingFilter;
    [ObservableProperty] private string _searchQuery = "";
    [ObservableProperty] private bool _hasQuery;
    [ObservableProperty] private bool _isFilterOpen;
    [ObservableProperty] private int _activeFilterCount;
    [ObservableProperty] private bool _hasActiveFilters;
    [ObservableProperty] private bool _hasRefinements;
    [ObservableProperty] private bool _isActionsOpen;
    [ObservableProperty] private bool _isBlockConfirmOpen;
    [ObservableProperty] private string _blockTargetName = "";
    [ObservableProperty] private BuddyCardViewModel? _selectedBuddy;

    public ObservableCollection<BuddyCardViewModel> Buddies { get; } = new();
    public ObservableCollection<FilterOption> GoalOptions { get; } = new();
    public ObservableCollection<FilterOption> LevelOptions { get; } = new();
    public ReportFormViewModel Report { get; }

    public FeedViewModel(Action<int> openChat)
    {
        _openChat = openChat;
        Report = new ReportFormViewModel((targetId, reason, comment) =>
            _user is not null &&
            DatabaseService.Instance.SubmitUserReport(_user.Id, targetId, reason, comment));

        foreach (var goal in new[] { "Похудение", "Набор массы", "Сила", "Выносливость", "Здоровье" })
            GoalOptions.Add(new FilterOption(goal, goal, OnGoalOptionChanged));

        LevelOptions.Add(new FilterOption("Новичок", "Новичок", OnLevelOptionChanged));
        LevelOptions.Add(new FilterOption("Средний уровень", "Средний", OnLevelOptionChanged));
        LevelOptions.Add(new FilterOption("Продвинутый", "Продвинутый", OnLevelOptionChanged));
    }

    public void Load(UserAccount user)
    {
        var ownerChanged = _user?.Id != user.Id;
        _user = user;
        Greeting = $"Привет, {user.FirstName}";
        Gym = user.Gym;

        if (ownerChanged)
            ResetFiltersCore();

        Refresh();
    }

    public void Reload() => Refresh();

    [RelayCommand]
    private void SetFilter(string? filter)
    {
        _filter = filter ?? "all";
        IsAllFilter = _filter == "all";
        IsOnlineFilter = _filter == "online";
        IsLookingFilter = _filter == "looking";
        RefreshResults();
    }

    [RelayCommand]
    private void CheckIn()
    {
        if (_user is null || IsCheckedIn) return;
        DatabaseService.Instance.CheckIn(_user.Id);
        Refresh();
    }

    [RelayCommand] private void OpenFilters() => IsFilterOpen = true;
    [RelayCommand] private void CloseFilters() => IsFilterOpen = false;
    [RelayCommand] private void ApplyFilters() => IsFilterOpen = false;

    [RelayCommand]
    private void ResetFilters()
    {
        ResetFiltersCore();
        RefreshResults();
    }

    [RelayCommand] private void ClearQuery() => SearchQuery = "";

    private void OpenActions(BuddyCardViewModel buddy)
    {
        SelectedBuddy = buddy;
        IsActionsOpen = true;
    }

    [RelayCommand]
    private void CloseActions()
    {
        IsActionsOpen = false;
        SelectedBuddy = null;
    }

    [RelayCommand]
    private void MessageSelected()
    {
        if (SelectedBuddy is null) return;

        var userId = SelectedBuddy.UserId;
        IsActionsOpen = false;
        SelectedBuddy = null;
        _openChat(userId);
    }

    [RelayCommand]
    private void AskReport()
    {
        if (SelectedBuddy is null) return;

        Report.Open(SelectedBuddy.UserId, SelectedBuddy.Title);
        IsActionsOpen = false;
        SelectedBuddy = null;
    }

    [RelayCommand]
    private void AskBlock()
    {
        if (SelectedBuddy is null) return;

        BlockTargetName = SelectedBuddy.Title;
        IsActionsOpen = false;
        IsBlockConfirmOpen = true;
    }

    [RelayCommand]
    private void CancelBlock()
    {
        IsBlockConfirmOpen = false;
        SelectedBuddy = null;
    }

    [RelayCommand]
    private void ConfirmBlock()
    {
        if (_user is null || SelectedBuddy is null) return;

        DatabaseService.Instance.BlockUser(_user.Id, SelectedBuddy.UserId);
        IsBlockConfirmOpen = false;
        SelectedBuddy = null;
        Refresh();
    }

    partial void OnSearchQueryChanged(string value)
    {
        HasQuery = !string.IsNullOrWhiteSpace(value);
        UpdateFilterState();

        if (_suspendFilters) return;
        RefreshResults();
    }

    private void OnGoalOptionChanged()
    {
        if (_suspendFilters) return;
        RefreshResults();
    }

    private void OnLevelOptionChanged()
    {
        if (_suspendFilters) return;

        var selected = LevelOptions.FirstOrDefault(option => option.IsSelected);
        if (selected is not null)
        {
            _suspendFilters = true;
            foreach (var option in LevelOptions)
            {
                if (!ReferenceEquals(option, selected))
                    option.IsSelected = false;
            }
            _suspendFilters = false;
        }

        RefreshResults();
    }

    private void ResetFiltersCore()
    {
        _suspendFilters = true;

        SearchQuery = "";
        HasQuery = false;
        foreach (var option in GoalOptions)
            option.IsSelected = false;
        foreach (var option in LevelOptions)
            option.IsSelected = false;

        _filter = "all";
        IsAllFilter = true;
        IsOnlineFilter = false;
        IsLookingFilter = false;
        _suspendFilters = false;

        UpdateFilterState();
    }

    private void Refresh()
    {
        var user = _user;
        if (user is null) return;

        _all = DatabaseService.Instance.GetFeed(user.Id, user.Gym);
        RefreshResults();
        RefreshCheckIn(user);
    }

    private void RefreshCheckIn(UserAccount user)
    {
        var checkIn = DatabaseService.Instance.GetTodayCheckIn(user.Id);
        IsCheckedIn = checkIn.HasValue;
        CheckInTitle = checkIn is null ? "Ты в зале?" : "Вы в зале";
        CheckInStatus = checkIn is null
            ? "Отметьтесь, чтобы товарищи увидели вас в поиске"
            : $"Отмечено в {checkIn.Value.ToLocalTime():HH:mm}";
    }

    private void RefreshResults()
    {
        if (_user is null) return;

        IEnumerable<Buddy> visible = _all;

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var query = SearchQuery.Trim();
            visible = visible.Where(buddy =>
                buddy.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                buddy.Goal.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                buddy.Activity.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var goals = GoalOptions
            .Where(option => option.IsSelected)
            .Select(option => option.Value)
            .ToHashSet();
        if (goals.Count > 0)
            visible = visible.Where(buddy => goals.Contains(buddy.Goal));

        var level = LevelOptions.FirstOrDefault(option => option.IsSelected)?.Value;
        if (level is not null)
            visible = visible.Where(buddy => buddy.Level == level);

        visible = _filter switch
        {
            "online" => visible.Where(buddy => buddy.IsOnline),
            "looking" => visible.Where(buddy => buddy.LookingForPartner),
            _ => visible
        };

        var ordered = visible
            .OrderByDescending(buddy => buddy.IsOnline)
            .ThenByDescending(buddy => buddy.MatchPercent)
            .ToList();

        Buddies.Clear();
        foreach (var buddy in ordered)
        {
            Buddies.Add(new BuddyCardViewModel(
                buddy,
                id => DatabaseService.Instance.SendPartnerRequest(_user!.Id, id),
                id => DatabaseService.Instance.AcceptIncomingRequest(id, _user!.Id),
                _openChat,
                OpenActions));
        }

        HasFeed = Buddies.Count > 0;
        OnlineCount = _all.Count(buddy => buddy.IsOnline);

        Summary = _all.Count == 0
            ? "Пока никого рядом"
            : ordered.Count == _all.Count
                ? $"{ordered.Count} {TimeAgo.Plural(ordered.Count, "товарищ", "товарища", "товарищей")} по залу"
                : $"Найдено {ordered.Count} из {_all.Count}";

        EmptyText = _all.Count == 0
            ? "В вашем зале пока никого нет. Измените зал в профиле или загляните позже."
            : !string.IsNullOrWhiteSpace(SearchQuery)
                ? $"По запросу «{SearchQuery.Trim()}» никого не нашлось."
                : HasActiveFilters
                    ? "С выбранными фильтрами никого не нашлось. Попробуйте изменить условия."
                    : "По этому фильтру никого не нашлось.";

        UpdateFilterState();
    }

    private void UpdateFilterState()
    {
        ActiveFilterCount = GoalOptions.Count(option => option.IsSelected)
            + (LevelOptions.Any(option => option.IsSelected) ? 1 : 0)
            + (_filter == "all" ? 0 : 1);

        HasActiveFilters = ActiveFilterCount > 0;
        HasRefinements = HasActiveFilters || HasQuery;
        HasQuery = !string.IsNullOrWhiteSpace(SearchQuery);
    }
}
