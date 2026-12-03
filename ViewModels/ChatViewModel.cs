using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;
using GymMate.Services;

namespace GymMate.ViewModels;

public partial class ChatViewModel : ObservableObject
{
    private readonly Action _back;
    private readonly Action _blocked;
    private readonly Action<int> _openProfile;
    private int _me;
    private int _partner;

    public ChatViewModel(Action back, Action blocked, Action<int> openProfile)
    {
        _back = back;
        _blocked = blocked;
        _openProfile = openProfile;
        Report = new ReportFormViewModel((targetId, reason, comment) =>
            DatabaseService.Instance.SubmitUserReport(_me, targetId, reason, comment));
    }

    public ReportFormViewModel Report { get; }

    [ObservableProperty] private string _partnerName = "";
    [ObservableProperty] private string _initial = "?";
    [ObservableProperty] private string _avatarPath = "";
    [ObservableProperty] private bool _isOnline;
    [ObservableProperty] private string _onlineText = "не в сети";
    [ObservableProperty] private string _messageText = "";
    [ObservableProperty] private string _sendError = "";
    [ObservableProperty] private bool _hasMessages;
    [ObservableProperty] private bool _isActionsOpen;
    [ObservableProperty] private bool _isBlockConfirmOpen;
    [ObservableProperty] private bool _isDeleteConfirmOpen;
    [ObservableProperty] private string _deleteMessagePreview = "";
    [ObservableProperty] private string _deleteError = "";

    private int _pendingDeleteMessageId;

    public ObservableCollection<ChatMessage> Messages { get; } = new();

    public bool Load(int currentUserId, int partnerUserId)
    {
        _me = currentUserId;
        _partner = partnerUserId;

        var partner = DatabaseService.Instance.GetChatPartner(currentUserId, partnerUserId);
        if (partner is null) return false;

        PartnerName = partner.Name;
        Initial = partner.Initial;
        AvatarPath = partner.AvatarPath;
        IsOnline = partner.IsOnline;
        OnlineText = partner.IsOnline ? "онлайн" : "не в сети";
        MessageText = "";
        SendError = "";
        IsActionsOpen = false;
        IsBlockConfirmOpen = false;
        IsDeleteConfirmOpen = false;
        DeleteMessagePreview = "";
        DeleteError = "";
        _pendingDeleteMessageId = 0;

        ReloadMessages();
        DatabaseService.Instance.MarkMessagesRead(_me, _partner);
        return true;
    }

    private void ReloadMessages()
    {
        var messages = DatabaseService.Instance.GetMessages(_me, _partner);

        DateTime? lastDay = null;
        bool? lastWasMine = null;
        foreach (var message in messages)
        {
            var localDate = message.SentAt.ToLocalTime().Date;
            if (lastDay != localDate)
            {
                message.DayLabel = TimeAgo.ChatDay(message.SentAt);
                lastDay = localDate;
                message.StartsGroup = true;
            }
            else if (lastWasMine != message.IsMine)
            {
                message.StartsGroup = true;
            }

            lastWasMine = message.IsMine;
        }

        Messages.Clear();
        foreach (var message in messages)
            Messages.Add(message);

        HasMessages = messages.Count > 0;
    }

    [RelayCommand]
    private void Send()
    {
        SendError = "";
        if (string.IsNullOrWhiteSpace(MessageText)) return;

        if (!DatabaseService.Instance.SendMessage(_me, _partner, MessageText))
        {
            SendError = "Не удалось отправить сообщение.";
            return;
        }

        MessageText = "";
        ReloadMessages();
        DatabaseService.Instance.MarkMessagesRead(_me, _partner);
    }

    [RelayCommand]
    private void Back()
    {
        if (IsDeleteConfirmOpen)
        {
            CancelDeleteMessage();
            return;
        }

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

        _back();
    }

    [RelayCommand] private void OpenActions() => IsActionsOpen = true;
    [RelayCommand] private void CloseActions() => IsActionsOpen = false;

    [RelayCommand]
    private void OpenPartnerProfile()
    {
        if (_partner == 0) return;
        _openProfile(_partner);
    }

    [RelayCommand]
    private void AskReport()
    {
        Report.Open(_partner, PartnerName);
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
        DatabaseService.Instance.BlockUser(_me, _partner);
        IsBlockConfirmOpen = false;
        _blocked();
    }

    [RelayCommand]
    private void RequestDeleteMessage(ChatMessage? message)
    {
        if (message is null || !message.IsMine) return;

        _pendingDeleteMessageId = message.Id;
        DeleteMessagePreview = message.Text.ReplaceLineEndings(" ").Trim();
        if (DeleteMessagePreview.Length > 120)
            DeleteMessagePreview = DeleteMessagePreview[..120] + "…";

        DeleteError = "";
        IsActionsOpen = false;
        IsBlockConfirmOpen = false;
        IsDeleteConfirmOpen = true;
    }

    [RelayCommand]
    private void CancelDeleteMessage()
    {
        _pendingDeleteMessageId = 0;
        DeleteMessagePreview = "";
        DeleteError = "";
        IsDeleteConfirmOpen = false;
    }

    [RelayCommand]
    private void ConfirmDeleteMessage()
    {
        if (_pendingDeleteMessageId == 0) return;

        if (!DatabaseService.Instance.DeleteMessage(_me, _pendingDeleteMessageId))
        {
            DeleteError = "Не удалось удалить сообщение. Возможно, оно уже удалено.";
            return;
        }

        _pendingDeleteMessageId = 0;
        DeleteMessagePreview = "";
        DeleteError = "";
        IsDeleteConfirmOpen = false;
        ReloadMessages();
    }
}
