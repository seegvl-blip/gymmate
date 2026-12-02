using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class RequestsViewModel : ObservableObject
{
    private int _userId;

    [ObservableProperty] private bool _hasIncoming;
    [ObservableProperty] private bool _hasOutgoing;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private int _incomingCount;
    [ObservableProperty] private int _outgoingCount;

    public ObservableCollection<RequestItemViewModel> Incoming { get; } = new();
    public ObservableCollection<RequestItemViewModel> Outgoing { get; } = new();

    public void Load(int userId)
    {
        _userId = userId;
        Incoming.Clear();
        Outgoing.Clear();

        foreach (var request in DatabaseService.Instance.GetIncomingRequests(userId))
            Incoming.Add(new RequestItemViewModel(request, Respond));

        foreach (var request in DatabaseService.Instance.GetOutgoingRequests(userId))
            Outgoing.Add(new RequestItemViewModel(request, Respond));

        IncomingCount = Incoming.Count;
        OutgoingCount = Outgoing.Count;
        HasIncoming = IncomingCount > 0;
        HasOutgoing = OutgoingCount > 0;
        IsEmpty = !HasIncoming && !HasOutgoing;
    }

    private void Respond(int requestId, string status)
    {
        DatabaseService.Instance.UpdateRequestStatus(requestId, status);
        Load(_userId);
    }
}
