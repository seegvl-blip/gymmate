using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GymMate.Services;

/// <summary>Загрузка и сохранение изображений профиля.</summary>
public static class AvatarStorage
{
    public const long MaxFileSize = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp" };

    public static string AvatarsFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GymMate", "avatars");

    public static ImageSource? Load(string? avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath)) return null;

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;

            if (IsPackAsset(avatarPath))
                image.UriSource = new Uri("pack://application:,,,/" + avatarPath, UriKind.Absolute);
            else if (Path.IsPathRooted(avatarPath) && File.Exists(avatarPath))
                image.UriSource = new Uri(avatarPath, UriKind.Absolute);
            else
                return null;

            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    public static string? Validate(string path)
    {
        if (!File.Exists(path))
            return "Файл не найден.";

        var extension = Path.GetExtension(path);
        if (!AllowedExtensions.Contains(extension))
            return "Выберите изображение в формате PNG, JPG или BMP.";

        try
        {
            if (new FileInfo(path).Length > MaxFileSize)
                return "Файл слишком большой — максимум 5 МБ.";
        }
        catch
        {
            return "Не удалось прочитать файл.";
        }

        return null;
    }

    public static string? SaveUserAvatar(int userId, string sourcePath)
    {
        var validationError = Validate(sourcePath);
        if (validationError is not null) return null;

        try
        {
            Directory.CreateDirectory(AvatarsFolder);
            var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
            var destination = Path.Combine(AvatarsFolder,
                $"user-{userId}-{DateTime.UtcNow:yyyyMMddHHmmssfff}{extension}");

            // Загружаем в память, чтобы не удерживать исходный файл.
            using (var source = File.OpenRead(sourcePath))
            using (var target = File.Create(destination))
                source.CopyTo(target);

            return destination;
        }
        catch
        {
            return null;
        }
    }

    public static void DeleteManaged(string? avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath)) return;
        if (!Path.IsPathRooted(avatarPath)) return;

        try
        {
            var fullPath = Path.GetFullPath(avatarPath);
            var folder = Path.GetFullPath(AvatarsFolder);
            if (!fullPath.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return;
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch
        {
            // Удаление старого файла не должно мешать сохранению профиля.
        }
    }

    public static bool IsManaged(string? avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath) || !Path.IsPathRooted(avatarPath))
            return false;

        try
        {
            var fullPath = Path.GetFullPath(avatarPath);
            var folder = Path.GetFullPath(AvatarsFolder);
            return fullPath.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static bool IsPackAsset(string path) =>
        path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("Assets\\", StringComparison.OrdinalIgnoreCase);
}
