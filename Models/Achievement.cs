namespace GymMate.Models;

public class Achievement
{
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Glyph { get; init; } = "";
    public bool IsUnlocked { get; init; }
}
