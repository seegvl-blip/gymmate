using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;

namespace GymMate.ViewModels;

public partial class RequestItemViewModel : ObservableObject
{
    private readonly Action<int, string> _respond;

    public RequestItemViewModel(PartnerRequestInfo info, Action<int, string> respond)
    {
        _respond = respond;
        Id = info.Id;
        Initial = info.Initial;
        AvatarPath = info.AvatarPath;
        Title = info.Title;
        GoalLevel = info.GoalLevel;
        Gym = info.Gym;
        CreatedText = info.CreatedText;
        Status = info.Status;
        StatusText = info.StatusText;
        IsIncoming = info.IsIncoming;
        CanRespond = info.IsIncoming && info.Status == "pending";
    }

    public int Id { get; }
    public string Initial { get; }
    public string AvatarPath { get; }
    public string Title { get; }
    public string GoalLevel { get; }
    public string Gym { get; }
    public string CreatedText { get; }
    public string Status { get; }
    public string StatusText { get; }
    public bool IsIncoming { get; }
    public bool CanRespond { get; }

    [RelayCommand] private void Accept() => _respond(Id, "accepted");
    [RelayCommand] private void Decline() => _respond(Id, "declined");
}
