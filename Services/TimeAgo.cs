using System.Globalization;

namespace GymMate.Services;

public static class TimeAgo
{
    private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static string Format(DateTime utc)
    {
        var local = utc.Kind == DateTimeKind.Utc ? utc.ToLocalTime() : utc;
        var delta = DateTime.Now - local;

        if (delta < TimeSpan.FromMinutes(1)) return "только что";
        if (delta < TimeSpan.FromHours(1)) return $"{Math.Max(1, (int)delta.TotalMinutes)} мин назад";
        if (delta < TimeSpan.FromHours(24)) return $"{(int)delta.TotalHours} ч назад";
        if (delta < TimeSpan.FromDays(2)) return $"вчера в {local:HH:mm}";
        return local.ToString("d MMM", Ru);
    }

    public static string Date(DateTime utc)
    {
        var local = utc.Kind == DateTimeKind.Utc ? utc.ToLocalTime() : utc;
        return local.ToString("d MMMM yyyy", Ru);
    }

    public static string Short(DateTime utc)
    {
        var local = utc.Kind == DateTimeKind.Utc ? utc.ToLocalTime() : utc;
        var delta = DateTime.Now - local;

        if (delta < TimeSpan.FromMinutes(1)) return "сейчас";
        if (delta < TimeSpan.FromHours(1)) return $"{(int)delta.TotalMinutes} мин";
        if (local.Date == DateTime.Today) return local.ToString("HH:mm");
        if (local.Date == DateTime.Today.AddDays(-1)) return "вчера";
        return local.ToString("d MMM", Ru);
    }

    public static string ChatDay(DateTime utc)
    {
        var local = utc.Kind == DateTimeKind.Utc ? utc.ToLocalTime() : utc;
        if (local.Date == DateTime.Today) return "Сегодня";
        if (local.Date == DateTime.Today.AddDays(-1)) return "Вчера";
        return local.ToString("d MMMM", Ru);
    }

    public static string MonthTitle(DateTime date)
    {
        var text = date.ToString("MMMM yyyy", Ru);
        return char.ToUpper(text[0], Ru) + text[1..];
    }

    public static string Plural(int count, string one, string few, string many)
    {
        var mod100 = Math.Abs(count) % 100;
        var mod10 = mod100 % 10;
        if (mod100 is >= 11 and <= 14) return many;
        return mod10 switch
        {
            1 => one,
            2 or 3 or 4 => few,
            _ => many
        };
    }
}
