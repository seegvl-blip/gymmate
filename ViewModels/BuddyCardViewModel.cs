using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;

namespace GymMate.ViewModels;

public partial class BuddyCardViewModel : ObservableObject
{
    private readonly Func<int, bool> _sendRequest;
    private readonly Func<int, bool> _acceptRequest;
    private readonly Action<int> _openChat;
    private readonly Action<BuddyCardViewModel> _openActions;
    private string _relation;

    public BuddyCardViewModel(Buddy buddy, Func<int, bool> sendRequest, Func<int, bool> acceptRequest,
        Action<int> openChat, Action<BuddyCardViewModel> openActions)
    {
        _sendRequest = sendRequest;
        _acceptRequest = acceptRequest;
        _openChat = openChat;
        _openActions = openActions;
        _relation = buddy.RelationStatus;

        UserId = buddy.UserId;
        Initial = buddy.Initial;
        AvatarPath = buddy.AvatarPath;
        Title = buddy.Title;
        GoalLevel = buddy.GoalLevel;
        Activity = string.IsNullOrWhiteSpace(buddy.Activity) ? "Тренировка в зале" : buddy.Activity;
        Gym = buddy.Gym;
        CheckedInText = buddy.CheckedInText;
        IsOnline = buddy.IsOnline;
        IsTrainer = buddy.IsTrainer;
        LookingForPartner = buddy.LookingForPartner;
        MatchText = buddy.MatchText;

        ApplyRelation(_relation);
    }

    public int UserId { get; }
    public string Initial { get; }
    public string AvatarPath { get; }
    public string Title { get; }
    public string GoalLevel { get; }
    public string Activity { get; }
    public string Gym { get; }
    public string CheckedInText { get; }
    public bool IsOnline { get; }
    public bool IsTrainer { get; }
    public bool LookingForPartner { get; }
    public string MatchText { get; }

    public bool IsPartner => _relation == "accepted";

    [ObservableProperty] private string _actionText = "Предложить тренировку";
    [ObservableProperty] private bool _actionEnabled = true;

    private void ApplyRelation(string relation)
    {
        _relation = relation;
        OnPropertyChanged(nameof(IsPartner));

        switch (relation)
        {
            case "accepted":
                ActionText = "Написать";
                ActionEnabled = true;
                break;
            case "outgoing":
                ActionText = "Заявка отправлена";
                ActionEnabled = false;
                break;
            case "incoming":
                ActionText = "Принять заявку";
                ActionEnabled = true;
                break;
            default:
                ActionText = LookingForPartner ? "Предложить тренировку" : "Поздороваться";
                ActionEnabled = true;
                break;
        }
    }

    [RelayCommand]
    private void Act()
    {
        if (_relation == "accepted")
        {
            _openChat(UserId);
            return;
        }

        if (!ActionEnabled) return;

        if (_relation == "incoming")
        {
            if (_acceptRequest(UserId))
                ApplyRelation("accepted");
            return;
        }

        if (_sendRequest(UserId))
            ApplyRelation("outgoing");
    }

    [RelayCommand]
    private void More() => _openActions(this);
}
