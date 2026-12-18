using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.App.Views;

namespace Peritum.Policy.App.Tests;

/// <summary>
/// Backlog B1 (2026-10-02): the Library page did not scroll. Each list sat inside an outer ScrollViewer, got unlimited
/// height, and swallowed the mouse wheel. Each long Library list must scroll with the wheel at the default window size.
/// </summary>
[Collection("Visual tree")]
public class LibraryScrollTests
{
    [Fact]
    public void Long_library_lists_scroll_with_the_mouse_wheel()
    {
        var failures = new List<string>();
        Exception? error = null;
        try
        {
            StaApp.Invoke(() => failures.AddRange(Check()));
        }
        catch (Exception ex)
        {
            error = ex;
        }

        if (error is not null)
            throw new Xunit.Sdk.XunitException(error.ToString());
        if (failures.Count > 0)
            throw new Xunit.Sdk.XunitException(string.Join(Environment.NewLine, failures));
    }

    private static List<string> Check()
    {
        using var temp = new TempFolder();
        var root = Repo.Root();
        var settings = new WorkspaceSettings
        {
            ContentFolder = Path.Combine(root, "content"),
            CompaniesFolder = Path.Combine(root, "companies"),
            OutputFolder = temp.Path,
            AsOfMode = "fixed",
            FixedAsOf = "2026-10-01",
            ReviewerInitials = "DS",
            Theme = "light"
        };
        var model = new MainViewModel(settings);
        var window = new MainWindow(model) { Width = 1180, Height = 760, Left = 20, Top = 20 };
        var failures = new List<string>();
        try
        {
            window.Show();
            Pump();
            model.Navigate("library");
            var library = Find<LibraryView>(window) ?? throw new InvalidOperationException("LibraryView not found.");

            foreach (var (tab, list) in new[] { ("frameworks", "FrameworkList"), ("controls", "ControlList"), ("risks", "RiskList") })
            {
                model.LibraryTab = tab;
                Pump();
                var box = (ListBox)library.FindName(list);
                var viewer = Find<ScrollViewer>(box);
                if (viewer is null)
                {
                    failures.Add($"{tab}: the list has no scroll viewer.");
                    continue;
                }

                if (viewer.ScrollableHeight <= 0)
                {
                    failures.Add($"{tab}: the list cannot scroll (scrollable height {viewer.ScrollableHeight}, viewport {viewer.ViewportHeight}).");
                    continue;
                }

                var before = viewer.VerticalOffset;
                // A real wheel event starts on the item under the pointer and bubbles up through the list's scroll viewer.
                var item = Find<ListBoxItem>(box) ?? (UIElement)viewer;
                item.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) { RoutedEvent = UIElement.MouseWheelEvent });
                Pump();
                if (viewer.VerticalOffset <= before)
                    failures.Add($"{tab}: the mouse wheel did not move the list (offset stayed {before}).");
            }
        }
        finally
        {
            window.Close();
        }

        return failures;
    }

    private static T? Find<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                return match;
            var deeper = Find<T>(child);
            if (deeper is not null)
                return deeper;
        }

        return null;
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
