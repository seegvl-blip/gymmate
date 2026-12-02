using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class BlockedUserItemViewModel : ObservableObject
{
    private readonly Action<int> _unblock;

    public BlockedUserItemViewModel(BlockedUserInfo info, Action<int> unblock)
    {
        _unblock = unblock;
        UserId = info.UserId;
        Name = info.Name;
        Initial = info.Initial;
        Gym = info.Gym;
        BlockedText = $"Заблокирован {TimeAgo.Date(info.BlockedAt).ToLowerInvariant()}";
    }

    public int UserId { get; }
    public string Name { get; }
    public string Initial { get; }
    public string Gym { get; }
    public string BlockedText { get; }

    [RelayCommand]
    private void Unblock() => _unblock(UserId);
}
