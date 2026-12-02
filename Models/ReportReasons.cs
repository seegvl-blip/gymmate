namespace GymMate.Models;

public static class ReportReasons
{
    public const string Spam = "spam";
    public const string Harassment = "harassment";
    public const string Fraud = "fraud";
    public const string Inappropriate = "inappropriate";
    public const string Other = "other";

    public static readonly IReadOnlyList<ReportReasonInfo> All = new[]
    {
        new ReportReasonInfo(Spam, "Спам",
            "Реклама, массовые сообщения или навязчивые предложения"),
        new ReportReasonInfo(Harassment, "Оскорбления",
            "Грубость, угрозы или унижение в переписке"),
        new ReportReasonInfo(Fraud, "Мошенничество",
            "Просьбы перевести деньги, подозрительные схемы"),
        new ReportReasonInfo(Inappropriate, "Неприемлемое поведение",
            "Преследование, давление или нарушение личных границ"),
        new ReportReasonInfo(Other, "Другое",
            "Причина, которую нужно описать в комментарии")
    };

    public static string Label(string value) =>
        All.FirstOrDefault(reason => reason.Value == value)?.Label ?? "Другое";

    public static bool IsValid(string value) =>
        All.Any(reason => reason.Value == value);
}

public sealed record ReportReasonInfo(string Value, string Label, string Description);
