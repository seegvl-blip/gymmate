using GymMate.Services;

namespace GymMate.Models;

public static class AuditActions
{
    public const string Register = "auth.register";
    public const string ProfileUpdate = "profile.update";
    public const string PhoneVerify = "phone.verify";
    public const string RoleChange = "role.change";
    public const string CheckIn = "checkin.create";
    public const string PartnerRequest = "partner.request";
    public const string PartnerAccept = "partner.accept";
    public const string PartnerDecline = "partner.decline";
    public const string Message = "message.send";
    public const string MessageDelete = "message.delete";
    public const string Block = "user.block";
    public const string Unblock = "user.unblock";
    public const string Report = "report.create";
    public const string ReportReview = "report.review";
    public const string Support = "support.create";
    public const string SupportAnswer = "support.answer";
    public const string TrainerSubmit = "trainer.submit";
    public const string TrainerApprove = "trainer.approve";
    public const string TrainerReject = "trainer.reject";
    public const string Workout = "workout.create";
    public const string ManagerCreate = "admin.manager.create";
    public const string ManagerAssign = "admin.manager.assign";
    public const string ManagerRemove = "admin.manager.remove";
    public const string TableUpdate = "admin.table.update";

    public static string Label(string? action) => action switch
    {
        Register => "Регистрация",
        ProfileUpdate => "Профиль обновлён",
        PhoneVerify => "Телефон подтверждён",
        RoleChange => "Смена роли",
        CheckIn => "Отметка в зале",
        PartnerRequest => "Заявка отправлена",
        PartnerAccept => "Заявка принята",
        PartnerDecline => "Заявка отклонена",
        Message => "Сообщение",
        MessageDelete => "Сообщение удалено",
        Block => "Блокировка",
        Unblock => "Разблокировка",
        Report => "Жалоба",
        ReportReview => "Жалоба рассмотрена",
        Support => "Обращение в поддержку",
        SupportAnswer => "Ответ поддержки",
        TrainerSubmit => "Анкета тренера",
        TrainerApprove => "Анкета одобрена",
        TrainerReject => "Анкета отклонена",
        Workout => "Назначена тренировка",
        ManagerCreate => "Создан менеджер",
        ManagerAssign => "Назначен менеджер",
        ManagerRemove => "Снята роль менеджера",
        TableUpdate => "Изменение таблицы",
        _ => "Изменение"
    };

    public static string Glyph(string? action) => action switch
    {
        Register => "\uE77B",
        ProfileUpdate => "\uE70F",
        PhoneVerify => "\uE717",
        RoleChange => "\uE8D4",
        CheckIn => "\uE73E",
        PartnerRequest or PartnerAccept or PartnerDecline => "\uE716",
        Message => "\uE8BD",
        MessageDelete => "\uE74D",
        Block or Unblock => "\uE72E",
        Report or ReportReview => "\uE7BA",
        Support or SupportAnswer => "\uE897",
        TrainerSubmit or TrainerApprove or TrainerReject => "\uE82D",
        Workout => "\uE787",
        ManagerCreate or ManagerAssign or ManagerRemove => "\uE7EF",
        TableUpdate => "\uE8A5",
        _ => "\uE946"
    };
}

public class AuditLogEntry
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string UserName { get; set; } = "";
    public string Action { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string Initial => string.IsNullOrWhiteSpace(UserName)
        ? "?"
        : UserName.Trim()[..1].ToUpperInvariant();
    public string ActionLabel => AuditActions.Label(Action);
    public string Glyph => AuditActions.Glyph(Action);
    public string TimeText => TimeAgo.Format(CreatedAt);
    public string CreatedText => CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
}
