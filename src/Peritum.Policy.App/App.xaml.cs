using System.Windows;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;

namespace Peritum.Policy.App;

public partial class App : Application
{
    private ThemeService? _theme;

    /// <summary>Set by the visual contrast test so startup does not open a window.</summary>
    public static bool UiTestHost { get; set; }

    public static Action<string>? ApplyTheme { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (TryWriteIcons(e.Args))
        {
            Shutdown();
            return;
        }

        if (UiTestHost)
            return;

        DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            ErrorLog.Write("unexpected", args.Exception.Message, args.Exception);
            MessageBox.Show(args.Exception.Message + Environment.NewLine + Environment.NewLine + "Details were saved to " + ErrorLog.PathName,
                Peritum.Policy.Core.Text.OutputCopy.Product, MessageBoxButton.OK, MessageBoxImage.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            ErrorLog.Write("crash", (args.ExceptionObject as Exception)?.Message ?? "unknown", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ErrorLog.Write("background", args.Exception.Message, args.Exception);
            args.SetObserved();
        };

        var settings = WorkspaceSettings.Load();
        _theme = new ThemeService();
        _theme.Apply(settings.Theme);
        ApplyTheme = choice =>
        {
            settings.Theme = choice;
            _theme.Apply(choice);
            settings.Save();
        };

        var window = new MainWindow(new MainViewModel(settings));
        window.Closed += (_, _) => Shutdown();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _theme?.Dispose();
        base.OnExit(e);
    }

    private static bool TryWriteIcons(string[] args)
    {
        if (args.Length < 2)
            return false;
        var verb = args[0].Trim().TrimStart('-', '/');
        if (!verb.Equals("write-icons", StringComparison.OrdinalIgnoreCase))
            return false;
        IconRaster.WriteRepo(args[1].Trim('"'));
        return true;
    }
}
