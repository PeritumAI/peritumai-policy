using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.App.Views;

namespace Peritum.Policy.App.Tests;

/// <summary>
/// 2026-10-19: "when I try to open controls it doesn't do anything". Every place called Controls must show something
/// visible, quickly: the editor's Controls tab, the Controls &amp; gaps page (before and after Run) and Library › Controls.
/// </summary>
[Collection("Visual tree")]
public class ControlsPagesTests
{
    [Fact]
    public void Every_controls_page_shows_content()
    {
        var report = new List<string>();
        var failures = new List<string>();
        Exception? error = null;
        try
        {
            StaApp.Invoke(() => Check(report, failures));
        }
        catch (Exception ex)
        {
            error = ex;
        }

        if (error is not null)
            throw new Xunit.Sdk.XunitException(error.ToString());
        if (failures.Count > 0)
            throw new Xunit.Sdk.XunitException(string.Join(Environment.NewLine, failures.Concat(report)));
        Console.WriteLine(string.Join(Environment.NewLine, report));
    }

    private static void Check(List<string> report, List<string> failures)
    {
        using var temp = new TempFolder();
        var root = Repo.Root();
        var settings = new WorkspaceSettings
        {
            ContentFolder = Path.Combine(root, "content"),
            CompaniesFolder = Path.Combine(root, "companies"),
            OutputFolder = Path.Combine(temp.Path, "out"),
            AsOfMode = "fixed",
            FixedAsOf = "2026-10-01",
            ReviewerInitials = "DS",
            Theme = "light"
        };
        var model = new MainViewModel(settings);
        var window = new MainWindow(model) { Width = 1180, Height = 760, Left = 20, Top = 20 };
        try
        {
            window.Show();
            Pump();
            model.Open(Path.Combine(root, "companies", "c00-testbed.yaml"));
            Pump();

            // 1. Company editor > Controls tab
            model.Navigate("editor");
            Pump();
            var clock = Stopwatch.StartNew();
            model.EditorTab = "controls";
            Pump();
            clock.Stop();
            var editor = Find<CompanyEditorView>(window)!;
            var body = (ContentControl)editor.FindName("Body");
            var sections = All<Button>((DependencyObject)body.Content).Where(button => Equals(button.Tag, "domain-section")).ToList();
            report.Add($"editor controls tab: {clock.ElapsedMilliseconds} ms, {sections.Count} domain sections");
            if (sections.Count < 10)
                failures.Add($"editor controls tab shows {sections.Count} domain sections");
            if (clock.ElapsedMilliseconds > 500)
                failures.Add($"editor controls tab took {clock.ElapsedMilliseconds} ms to open");
            sections[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Pump();
            var radios = All<RadioButton>((DependencyObject)body.Content).Where(radio => radio.IsVisible && radio.ActualHeight > 0).ToList();
            report.Add($"first domain opened: {radios.Count} radios visible");
            if (radios.Count < 3)
                failures.Add("opening a domain shows no status choices");

            // 2. Controls & gaps page before a run
            model.Navigate("controls");
            Pump();
            var page = Find<ControlsView>(window)!;
            var card = Find<RunFirstCard>(page);
            report.Add($"controls page before run: visible={page.IsVisible} card={card?.IsVisible} text='{FirstVisibleText(page)}'");
            if (card is null || !card.IsVisible || Find<Button>(card) is not { IsVisible: true })
                failures.Add("controls page before a run does not show the Run card");

            // 3. Controls & gaps page after a run
            model.RunCommand.Execute(null);
            Pump();
            model.Navigate("controls");
            Pump();
            var list = Find<ListBox>(page);
            report.Add($"controls page after run: hasResult={model.HasResult} rows={list?.Items.Count} summary='{model.RunSummary}'");
            if (list is null || list.Items.Count == 0 || !list.IsVisible)
                failures.Add($"controls page after run shows no rows (run summary: {model.RunSummary})");

            // 4. Library > Controls
            model.Navigate("library");
            model.LibraryTab = "controls";
            Pump();
            var library = Find<LibraryView>(window)!;
            var libraryList = (ListBox)library.FindName("ControlList");
            report.Add($"library controls: visible={libraryList.IsVisible} rows={libraryList.Items.Count}");
            if (!libraryList.IsVisible || libraryList.Items.Count == 0)
                failures.Add("library controls tab shows nothing");
        }
        finally
        {
            window.Close();
        }
    }

    private static string FirstVisibleText(DependencyObject parent)
    {
        foreach (var text in All<TextBlock>(parent))
        {
            if (text.IsVisible && !string.IsNullOrWhiteSpace(text.Text))
                return text.Text;
        }

        return "";
    }

    private static int Count<T>(DependencyObject? parent) where T : DependencyObject => parent is null ? 0 : All<T>(parent).Count();

    private static IEnumerable<T> All<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                yield return match;
            foreach (var deeper in All<T>(child))
                yield return deeper;
        }
    }

    private static T? Find<T>(DependencyObject parent) where T : DependencyObject => All<T>(parent).FirstOrDefault();

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
