using System.Globalization;
using System.IO;
using System.Text;

namespace Peritum.Policy.App.Services;

/// <summary>
/// Plain-text log of errors and failed runs, so a problem the user saw can be read back later.
/// %LOCALAPPDATA%\PeritumAI Policy\errors.log, next to settings.json. Kept under about 1 MB. Never throws.
/// </summary>
public static class ErrorLog
{
    private const long MaxBytes = 1_000_000;
    private static readonly object Gate = new();

    public static string PathName { get; set; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PeritumAI Policy", "errors.log");

    public static void Write(string what, string message, Exception? exception = null)
    {
        try
        {
            var entry = new StringBuilder()
                .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                .Append(" [").Append(what).Append("] ")
                .Append(message.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal))
                .AppendLine();
            if (exception is not null)
                entry.AppendLine(exception.ToString());
            lock (Gate)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PathName)!);
                if (File.Exists(PathName) && new FileInfo(PathName).Length > MaxBytes)
                    File.Move(PathName, PathName + ".old", overwrite: true);
                File.AppendAllText(PathName, entry.ToString(), Encoding.UTF8);
            }
        }
        catch (Exception)
        {
            // Logging must never take the app down.
        }
    }
}
