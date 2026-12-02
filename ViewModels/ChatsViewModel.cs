using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class ChatsViewModel : ObservableObject
{
    private readonly Action<int> _openChat;

    public ChatsViewModel(Action<int> openChat)
    {
        _openChat = openChat;
    }

    [ObservableProperty] private bool _hasChats;
    [ObservableProperty] private bool _isEmpty = true;
    [ObservableProperty] private string _summary = "Личные сообщения с напарниками";
    [ObservableProperty] private int _unreadTotal;
    [ObservableProperty] private bool _hasUnread;
    [ObservableProperty] private string _unreadText = "";

    public ObservableCollection<ChatSummary> Chats { get; } = new();

    public void Load(int userId)
    {
        var chats = DatabaseService.Instance.GetChats(userId);

        Chats.Clear();
        foreach (var chat in chats)
            Chats.Add(chat);

        HasChats = chats.Count > 0;
        IsEmpty = !HasChats;
        UnreadTotal = chats.Sum(chat => chat.UnreadCount);
        HasUnread = UnreadTotal > 0;
        UnreadText = UnreadTotal > 99
            ? "99+ новых"
            : $"{UnreadTotal} {TimeAgo.Plural(UnreadTotal, "новое", "новых", "новых")}";
        Summary = HasChats
            ? $"{chats.Count} {TimeAgo.Plural(chats.Count, "диалог", "диалога", "диалогов")}"
            : "Личные сообщения с напарниками";
    }

    [RelayCommand]
    private void OpenChat(int userId) => _openChat(userId);
}
