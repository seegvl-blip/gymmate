using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GymMate.Models;

namespace GymMate.ViewModels;

public partial class SupportRequestItemViewModel : ObservableObject
{
    private readonly Func<int, string, bool>? _answer;

    public SupportRequestItemViewModel(SupportRequest request,
        Func<int, string, bool>? answer = null)
    {
        _answer = answer;
        Id = request.Id;
        UserId = request.UserId;
        UserName = request.UserName;
        UserEmail = request.UserEmail;
        Subject = request.Subject;
        Message = request.Message;
        Status = request.Status;
        CreatedText = request.CreatedText;
        AnsweredText = request.AnsweredText;
        Reply = request.Reply;
    }

    public int Id { get; }
    public int UserId { get; }
    public string UserName { get; }
    public string UserEmail { get; }
    public string Subject { get; }
    public string Message { get; }
    public string Status { get; }
    public string CreatedText { get; }
    public string AnsweredText { get; }
    public string Reply { get; }

    public string Initial => string.IsNullOrWhiteSpace(UserName)
        ? "?"
        : UserName.Trim()[..1].ToUpperInvariant();

    public bool IsOpen => Status == SupportRequestStatus.Open;
    public bool IsAnswered => Status == SupportRequestStatus.Answered;
    public bool IsClosed => Status == SupportRequestStatus.Closed;
    public bool HasReply => !string.IsNullOrWhiteSpace(Reply);
    public bool CanAnswer => _answer is not null && IsOpen;

    public string StatusLabel => Status switch
    {
        SupportRequestStatus.Answered => "Отвечено",
        SupportRequestStatus.Closed => "Закрыто",
        _ => "Открыто"
    };

    [ObservableProperty] private string _replyDraft = "";
    [ObservableProperty] private string _error = "";

    [RelayCommand]
    private void SendReply()
    {
        Error = "";
        var reply = ReplyDraft.Trim();
        if (reply.Length < 2)
        {
            Error = "Введите ответ пользователю.";
            return;
        }

        if (_answer is null) return;

        if (!_answer(Id, reply))
        {
            Error = "Не удалось отправить ответ: возможно, обращение уже обработано.";
            return;
        }

        ReplyDraft = "";
    }
}
