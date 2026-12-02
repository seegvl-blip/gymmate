using System.IO;
using System.Windows;

namespace GymMate.Services;

public static class ThemeService
{
    private static readonly string ThemeFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GymMate", "theme.txt");

    public static bool IsDark { get; private set; }

    public static bool LoadSavedDark()
    {
        try
        {
            if (!File.Exists(ThemeFile)) return false;
            return File.ReadAllText(ThemeFile).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static void Apply(bool dark, bool persist = true)
    {
        IsDark = dark;

        var app = Application.Current;
        if (app is not null)
        {
            var dictionaries = app.Resources.MergedDictionaries;
            var old = dictionaries.FirstOrDefault(
                d => d.Source?.OriginalString.Contains("Colors.") == true);

            var next = new ResourceDictionary
            {
                Source = new Uri(
                    $"Themes/Colors.{(dark ? "Dark" : "Light")}.xaml",
                    UriKind.Relative)
            };

            if (old is not null) dictionaries.Remove(old);
            dictionaries.Insert(0, next);
        }

        if (!persist) return;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ThemeFile)!);
            File.WriteAllText(ThemeFile, dark ? "dark" : "light");
        }
        catch (IOException)
        {
            // Настройка темы не критична для работы приложения.
        }
        catch (UnauthorizedAccessException)
        {
            // Настройка темы не критична для работы приложения.
        }
    }
}
