namespace GymMate.Models;

public class BlockedUserInfo
{
    public int UserId { get; init; }
    public string Name { get; init; } = "";
    public string Gym { get; init; } = "";
    public DateTime BlockedAt { get; init; }

    public string Initial => string.IsNullOrWhiteSpace(Name)
        ? "?"
        : Name.Trim()[..1].ToUpperInvariant();
}
