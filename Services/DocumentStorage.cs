using System.Diagnostics;
using System.IO;

namespace GymMate.Services;

public sealed record StoredDocument(string FileName, string FilePath);

public sealed class DocumentSaveResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public IReadOnlyList<StoredDocument> Documents { get; init; } = Array.Empty<StoredDocument>();

    public static DocumentSaveResult Fail(string error) => new() { Success = false, Error = error };
    public static DocumentSaveResult Ok(IReadOnlyList<StoredDocument> documents) =>
        new() { Success = true, Documents = documents };
}

public static class DocumentStorage
{
    private const long MaxFileSize = 10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".doc", ".docx"
    };

    public static string? Validate(IEnumerable<string> paths)
    {
        var files = paths.Where(path => !string.IsNullOrWhiteSpace(path)).ToList();
        if (files.Count == 0)
            return "Прикрепите хотя бы один документ: сертификат, награду или диплом.";
        if (files.Count > 10)
            return "Можно прикрепить не больше 10 документов.";

        foreach (var path in files)
        {
            if (!File.Exists(path))
                return $"Файл не найден: {Path.GetFileName(path)}.";

            var extension = Path.GetExtension(path);
            if (!AllowedExtensions.Contains(extension))
                return $"Формат {extension} не поддерживается. Используйте PDF, JPG, PNG, DOC или DOCX.";

            if (new FileInfo(path).Length > MaxFileSize)
                return $"Файл {Path.GetFileName(path)} больше 10 МБ.";
        }

        return null;
    }

    public static DocumentSaveResult Save(int userId, IEnumerable<string> paths)
    {
        var files = paths.Where(path => !string.IsNullOrWhiteSpace(path)).ToList();
        var validationError = Validate(files);
        if (validationError is not null)
            return DocumentSaveResult.Fail(validationError);

        var stored = new List<StoredDocument>();
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GymMate", "documents", userId.ToString());
            Directory.CreateDirectory(folder);

            foreach (var path in files)
            {
                var extension = Path.GetExtension(path);
                var target = Path.Combine(folder, $"{Guid.NewGuid():N}{extension}");
                File.Copy(path, target, overwrite: false);
                stored.Add(new StoredDocument(Path.GetFileName(path), target));
            }

            return DocumentSaveResult.Ok(stored);
        }
        catch (Exception exception)
        {
            Delete(stored.Select(document => document.FilePath));
            return DocumentSaveResult.Fail($"Не удалось сохранить документы: {exception.Message}");
        }
    }

    public static void Delete(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch
            {
                // Удаление временных файлов не должно ломать основной сценарий.
            }
        }
    }

    public static void Open(string path)
    {
        if (!File.Exists(path)) return;

        Process.Start(new ProcessStartInfo(path)
        {
            UseShellExecute = true
        });
    }
}
