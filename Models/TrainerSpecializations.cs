namespace GymMate.Models;

public static class TrainerSpecializations
{
    public static IReadOnlyList<string> All { get; } = new[]
    {
        "Силовые тренировки",
        "Функциональный тренинг",
        "Похудение и тонус",
        "Кардио и выносливость",
        "Йога и растяжка",
        "Бокс и единоборства"
    };
}
