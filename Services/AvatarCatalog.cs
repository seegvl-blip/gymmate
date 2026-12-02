namespace GymMate.Services;

/// <summary>
/// Набор аватаров, поставляемых вместе с приложением, и правила их выбора.
/// Менеджеры и администраторы аватары не получают — у них остаются инициалы.
/// </summary>
public static class AvatarCatalog
{
    public const string AssetFolder = "Assets/Avatars/";

    private static readonly string[] MaleAvatars =
    {
        AssetFolder + "default-m1.png",
        AssetFolder + "default-m2.png",
        AssetFolder + "default-m3.png",
        AssetFolder + "default-m4.png",
        AssetFolder + "default-m5.png",
        AssetFolder + "default-m6.png"
    };

    private static readonly string[] FemaleAvatars =
    {
        AssetFolder + "default-f1.png",
        AssetFolder + "default-f2.png",
        AssetFolder + "default-f3.png",
        AssetFolder + "default-f4.png",
        AssetFolder + "default-f5.png",
        AssetFolder + "default-f6.png"
    };

    /// <summary>Персональные аватары демонстрационных аккаунтов из seed.sql.</summary>
    public static string? ForDemoEmail(string email) => email.Trim().ToLowerInvariant() switch
    {
        "alex@gymmate.ru" => AssetFolder + "alex.png",
        "masha@gymmate.ru" => AssetFolder + "masha.png",
        "sergey@gymmate.ru" => AssetFolder + "sergey.png",
        "elena@gymmate.ru" => AssetFolder + "elena.png",
        _ => null
    };

    /// <summary>Стабильный аватар для нового пользователя (до получения Id).</summary>
    public static string DefaultFor(string name, string email)
    {
        var seed = StableHash($"{name.Trim().ToLowerInvariant()}|{email.Trim().ToLowerInvariant()}");
        return Pick(name, seed);
    }

    /// <summary>Стабильный аватар для существующего пользователя.</summary>
    public static string DefaultFor(int userId, string name) =>
        Pick(name, Math.Abs(userId - 1));

    public static string Pick(string name, int seed)
    {
        var pool = LooksFemale(name) ? FemaleAvatars : MaleAvatars;
        return pool[Math.Abs(seed) % pool.Length];
    }

    public static bool IsBundled(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        (path.StartsWith(AssetFolder, StringComparison.OrdinalIgnoreCase) ||
         path.StartsWith("Assets\\", StringComparison.OrdinalIgnoreCase));

    private static bool LooksFemale(string name)
    {
        var first = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? "";
        if (first.Length == 0) return false;

        var lower = first.ToLowerInvariant();
        if (lower is "никита" or "илья" or "данила" or "кузьма" or "фома" or "савва")
            return false;

        return lower.EndsWith('а') || lower.EndsWith('я');
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 2166136261u;
            foreach (var symbol in value)
            {
                hash ^= symbol;
                hash *= 16777619u;
            }

            return (int)(hash & 0x7FFFFFFF);
        }
    }
}
