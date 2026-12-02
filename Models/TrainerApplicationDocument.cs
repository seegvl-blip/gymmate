namespace GymMate.Models;

public class TrainerApplicationDocument
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public string FileName { get; set; } = "";
    public string FilePath { get; set; } = "";
    public DateTime UploadedAt { get; set; }

    public string UploadedText => $"Загружен {UploadedAt.ToLocalTime():dd.MM.yyyy}";
}
