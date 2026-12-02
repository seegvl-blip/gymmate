using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class PartnerProfileViewModel : ObservableObject
{
    private readonly Action<int> _openChat;
    private readonly Action _blocked;
    private int _me;
    private int _partnerId;

    public PartnerProfileViewModel(Action<int> openChat, Action blocked)
    {
        _openChat = openChat;
        _blocked = blocked;
        Report = new ReportFormViewModel((targetId, reason, comment) =>
            DatabaseService.Instance.SubmitUserReport(_me, targetId, reason, comment));
    }

    public ReportFormViewModel Report { get; }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private int _age;
    [ObservableProperty] private string _initial = "?";
    [ObservableProperty] private string _avatarPath = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _goalLevel = "";
    [ObservableProperty] private string _locationLine = "";
    [ObservableProperty] private string _aboutText = "";
    [ObservableProperty] private string _schedule = "";
    [ObservableProperty] private string _roleLabel = "";
    [ObservableProperty] private string _memberSinceText = "";
    [ObservableProperty] private int _workoutsCount;
    [ObservableProperty] private int _partnersCount;
    [ObservableProperty] private int _streakWeeks;
    [ObservableProperty] private string _streakWeeksCaption = "недель серии";
    [ObservableProperty] private bool _isActionsOpen;
    [ObservableProperty] private bool _isBlockConfirmOpen;

    public bool Load(int currentUserId, int partnerUserId)
    {
        _me = currentUserId;
        _partnerId = partnerUserId;

        var profile = DatabaseService.Instance.GetPartnerProfile(currentUserId, partnerUserId);
        if (profile is null) return false;

        Name = profile.Name;
        Age = profile.Age;
        Initial = profile.Initial;
        AvatarPath = profile.AvatarPath;
        Title = profile.Title;
        GoalLevel = profile.GoalLevel;
        LocationLine = profile.LocationLine;
        AboutText = profile.AboutText;
        Schedule = profile.Schedule;
        RoleLabel = profile.RoleLabel;
        MemberSinceText = profile.MemberSinceText;
        WorkoutsCount = profile.WorkoutsCount;
        PartnersCount = profile.PartnersCount;
        StreakWeeks = profile.StreakWeeks;
        StreakWeeksCaption = TimeAgo.Plural(profile.StreakWeeks,
            "неделя серии", "недели серии", "недель серии");

        IsActionsOpen = false;
        IsBlockConfirmOpen = false;
        return true;
    }

    [RelayCommand]
    private void Back()
    {
        if (IsBlockConfirmOpen)
        {
            IsBlockConfirmOpen = false;
            return;
        }

        if (IsActionsOpen)
        {
            IsActionsOpen = false;
            return;
        }

        _openChat(_partnerId);
    }

    [RelayCommand] private void OpenActions() => IsActionsOpen = true;
    [RelayCommand] private void CloseActions() => IsActionsOpen = false;

    [RelayCommand]
    private void AskReport()
    {
        Report.Open(_partnerId, Name);
        IsActionsOpen = false;
    }

    [RelayCommand]
    private void AskBlock()
    {
        IsActionsOpen = false;
        IsBlockConfirmOpen = true;
    }

    [RelayCommand] private void CancelBlock() => IsBlockConfirmOpen = false;

    [RelayCommand]
    private void ConfirmBlock()
    {
        DatabaseService.Instance.BlockUser(_me, _partnerId);
        IsBlockConfirmOpen = false;
        IsActionsOpen = false;
        _blocked();
    }
}
