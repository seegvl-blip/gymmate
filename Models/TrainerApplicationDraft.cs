namespace GymMate.Models;

public sealed class TrainerApplicationDraft
{
    public string Specialization { get; init; } = "";
    public int ExperienceYears { get; init; }
    public string About { get; init; } = "";
    public IReadOnlyList<string> DocumentPaths { get; init; } = Array.Empty<string>();
}
