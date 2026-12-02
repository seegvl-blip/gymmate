using System.IO;
using System.Windows;
using Microsoft.Data.SqlClient;

namespace GymMate;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            LogStartupError(ex);

            var root = ex.GetBaseException();
            var message = IsDatabaseFailure(ex)
                ? "Не удалось подключиться к Microsoft SQL Server.\n\n" +
                  "Проверьте, что сервер запущен и база доступна. " +
                  "Строку подключения можно задать в переменной окружения GYMMATE_CONNECTION.\n\n" +
                  root.Message
                : "Не удалось запустить приложение.\n\n" + root.Message;

            MessageBox.Show(message, "GymMate", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static bool IsDatabaseFailure(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is SqlException or TimeoutException)
                return true;
        }

        return false;
    }

    private static void LogStartupError(Exception ex)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "GymMate");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "startup-error.log"), ex.ToString());
        }
        catch
        {
            // Логирование не должно мешать показу сообщения об ошибке.
        }
    }
}
