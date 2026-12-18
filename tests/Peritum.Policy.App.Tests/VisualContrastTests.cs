using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;
using Peritum.Protect.App.Themes;

namespace Peritum.Policy.App.Tests;

[Collection("Visual tree")]
public class VisualContrastTests
{
    [Fact]
    public void Visible_text_meets_wcag_aa_in_light_dark_and_high_contrast()
    {
        var failures = new List<string>();
        Exception? error = null;
        try
        {
            StaApp.Invoke(() => failures.AddRange(CheckThemes()));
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

    private static List<string> CheckThemes()
    {
        using var temp = new TempFolder();
        var theme = new ThemeService();
        var failures = new List<string>();
        var root = Repo.Root();
        var settings = new WorkspaceSettings
        {
            ContentFolder = Path.Combine(root, "content"),
            CompaniesFolder = Path.Combine(root, "companies"),
            OutputFolder = temp.Path,
            AsOfMode = "fixed",
            FixedAsOf = "2026-10-01",
            ReviewerInitials = "DS",
            Theme = "light",
            Mode = "expert"
        };
        var model = new MainViewModel(settings);
        var window = Create(model);
        theme.Apply("light", false);
        var light = WindowColor(window);
        theme.Apply("dark", false);
        Pump();
        var dark = WindowColor(window);
        if (light == dark)
            failures.Add("Dark theme did not restyle the open window (background stayed #" + light + ")");

        var company = Path.Combine(root, "companies", "c00-testbed.yaml");
        model.Open(company);
        model.Run();
        if (!model.HasResult)
            failures.Add("Run did not produce a study. " + model.RunSummary);

        foreach (var (name, choice, highContrast) in new (string, string, bool)[]
        {
            ("Light", "light", false),
            ("Dark", "dark", false),
            ("High contrast", "light", true)
        })
        {
            theme.Apply(choice, highContrast);
            Pump();
            failures.AddRange(CheckPages(window, model, name));
        }

        window.Close();
        theme.Dispose();
        return failures;
    }

    private static MainWindow Create(MainViewModel model)
    {
        var window = new MainWindow(model)
        {
            Width = 1180,
            Height = 760,
            Left = 20,
            Top = 20
        };
        window.Show();
        Pump();
        return window;
    }

    private static string WindowColor(Window window)
    {
        if (window.Background is SolidColorBrush solid)
            return Hex(Color.FromRgb(solid.Color.R, solid.Color.G, solid.Color.B));
        return "none";
    }

    private static List<string> CheckPages(MainWindow window, MainViewModel model, string theme)
    {
        var failures = new List<string>();
        void Page(string page, string editor, string library, string review)
        {
            model.Navigate(page);
            if (editor.Length > 0)
                model.EditorTab = editor;
            if (library.Length > 0)
                model.LibraryTab = library;
            if (review.Length > 0)
                model.ReviewTab = review;
            Pump();
            if (page is "settings" or "controls" or "library")
                OpenCombos(window);
            failures.AddRange(ShellChrome(window, theme + " / " + page + " " + editor + library + review));
            failures.AddRange(Walk(window, theme + " / " + page + " " + editor + library + review));
            if (page is "settings" or "controls" or "library")
                CloseCombos(window);
        }

        Page("companies", "", "", "");
        Page("editor", "profile", "", "");
        Page("editor", "systems", "", "");
        Page("editor", "controls", "", "");
        Page("editor", "risks", "", "");
        Page("overview", "", "", "");
        Page("systems", "", "", "");
        if (model.Systems.Count > 0)
        {
            model.Systems[0].Open = true;
            Pump();
            failures.AddRange(Walk(window, theme + " / system detail"));
            model.WhySystemCommand.Execute(model.Systems[0]);
            Pump();
            foreach (Window extra in Application.Current.Windows.OfType<Window>().ToArray())
            {
                if (extra == window)
                    continue;
                failures.AddRange(Walk(extra, theme + " / why"));
                extra.Close();
            }
        }

        Page("frameworks", "", "", "");
        Page("policies", "", "", "");
        Page("controls", "", "", "");
        Page("risks", "", "", "");
        Page("review", "", "", "needs_review");
        Page("review", "", "", "verify");
        Page("review", "", "", "disagreement");
        Page("library", "", "frameworks", "");
        Page("library", "", "controls", "");
        Page("library", "", "crosswalk", "");
        Page("library", "", "risks", "");
        Page("library", "", "queue", "");
        model.LawTexts.Open("euaia:art-26-1");
        Page("library", "", "law", "");
        Page("settings", "", "", "");
        Page("help", "", "", "");
        failures.AddRange(CheckSimple(window, model, theme));
        window.Width = 900;
        Pump();
        failures.AddRange(ShellChrome(window, theme + " / collapsed"));
        failures.AddRange(Walk(window, theme + " / collapsed"));
        model.SetMode("simple");
        Pump();
        failures.AddRange(ShellChrome(window, theme + " / collapsed simple"));
        model.SetMode("expert");
        window.Width = 1180;
        Pump();
        if (failures.Count == 0 && !Counted(window))
            failures.Add(theme + ": visual tree had no text to check");
        return failures;
    }

    private static List<string> CheckSimple(MainWindow window, MainViewModel model, string theme)
    {
        var failures = new List<string>();
        model.SetMode("simple");
        Pump();
        foreach (var page in new[] { "companies", "questions", "overview", "policies", "controls", "risks", "help", "settings" })
        {
            model.Navigate(page);
            Pump();
            if (page is "settings" or "controls")
                OpenCombos(window);
            failures.AddRange(ShellChrome(window, theme + " / simple " + page));
            failures.AddRange(Walk(window, theme + " / simple " + page));
            if (page is "settings" or "controls")
                CloseCombos(window);
        }

        foreach (var id in new[] { "Editor", "Systems", "Frameworks", "Review", "Library" })
        {
            if (Shown(window, id))
                failures.Add(theme + ": simple mode still shows " + id);
        }

        if (!Shown(window, "Questions") || !Shown(window, "PolicyPack"))
            failures.Add(theme + ": simple mode is missing Questions or Your policy pack");

        model.Navigate("systems");
        if (model.Systems.Count > 0)
        {
            model.Systems[0].Open = true;
            Pump();
            if (Shown(window, "Why"))
                failures.Add(theme + ": simple mode shows the trace");
        }

        model.SetMode("expert");
        Pump();
        return failures;
    }

    private static IEnumerable<string> ShellChrome(DependencyObject window, string where)
    {
        if (!Shown(window, "ModeSimple") || !Shown(window, "ModeExpert"))
            yield return where + ": mode switch is not visible";
        if (!Shown(window, "Explanations"))
            yield return where + ": explanations toggle is not visible";
    }

    private static bool Shown(DependencyObject root, string id)
    {
        if (root is UIElement element && !element.IsVisible)
            return false;
        if (root is FrameworkElement framework && AutomationProperties.GetAutomationId(framework) == id)
            return true;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            if (Shown(VisualTreeHelper.GetChild(root, i), id))
                return true;
        }

        return false;
    }

    private static bool Counted(DependencyObject root)
    {
        var count = 0;
        Visit(root, _ => count++);
        return count > 0;
    }

    private static void Visit(DependencyObject node, Action<DependencyObject> hit)
    {
        if (node is UIElement element && !element.IsVisible)
            return;
        if (node is TextBlock or TextBox or ComboBox)
            hit(node);
        var children = VisualTreeHelper.GetChildrenCount(node);
        for (var i = 0; i < children; i++)
            Visit(VisualTreeHelper.GetChild(node, i), hit);
    }

    private static List<string> Walk(DependencyObject root, string page)
    {
        var failures = new List<string>();
        var seen = 0;
        Visit(root, node =>
        {
            foreach (var sample in Samples(node))
            {
                seen++;
                var failure = Measure(page, sample);
                if (failure is not null)
                    failures.Add(failure);
            }
        });
        if (seen == 0)
            failures.Add(page + ": no visible text");
        return failures;
    }

    private static IEnumerable<TextSample> Samples(DependencyObject node)
    {
        switch (node)
        {
            case TextBlock block:
                var text = block.Text;
                if (string.IsNullOrWhiteSpace(text))
                    text = string.Concat(block.Inlines.OfType<System.Windows.Documents.Run>().Select(run => run.Text));
                if (string.IsNullOrWhiteSpace(text))
                    yield break;
                yield return new TextSample(Kind(block), text, block.Foreground, block.FontSize, block.FontWeight, block);
                break;
            case TextBox box:
                yield return new TextSample("TextBox", string.IsNullOrEmpty(box.Text) ? "(empty)" : box.Text, box.Foreground, box.FontSize, box.FontWeight, box);
                break;
            case ComboBox combo:
                var label = combo.Text;
                if (string.IsNullOrWhiteSpace(label) && combo.SelectedItem is not null)
                    label = combo.SelectedItem.ToString() ?? "";
                yield return new TextSample("ComboBox", string.IsNullOrWhiteSpace(label) ? "(combo)" : label, combo.Foreground, combo.FontSize, combo.FontWeight, combo);
                break;
        }
    }

    private static string? Measure(string page, TextSample sample)
    {
        if (sample.Element is FrameworkElement box && (box.ActualWidth < 1 || box.ActualHeight < 1))
            return null;
        var foreground = BrushColor(sample.Foreground);
        if (foreground is null)
            return Line(page, sample, "n/a", "n/a", 0) + " foreground is not a solid color";
        var background = OpaqueBackground(sample.Element);
        var opacity = OpacityUntil(sample.Element, background.Owner);
        var effective = Blend(foreground.Value, background.Color, (foreground.Value.A / 255d) * opacity);
        var ratio = Contrast.Ratio(Hex(effective), Hex(background.Color));
        var large = sample.Size >= 24 || (sample.Size >= 18.66 && sample.Weight >= FontWeights.Bold);
        var minimum = large ? 3.0 : 4.5;
        if (ratio + 0.01 >= minimum)
            return null;
        return Line(page, sample, Hex(effective), Hex(background.Color), ratio);
    }

    private static string Line(string page, TextSample sample, string foreground, string background, double ratio)
    {
        var text = sample.Text.Replace("\r", " ").Replace("\n", " ").Trim();
        if (text.Length > 40)
            text = text[..40];
        return page + " | " + sample.Kind + " | \"" + text + "\" | fg #" + foreground + " | bg #" + background + " | " + ratio.ToString("0.00");
    }

    private static string Kind(DependencyObject node)
    {
        if (Ancestor<ComboBox>(node) is not null)
            return "ComboBox";
        if (Ancestor<CheckBox>(node) is not null)
            return "CheckBox";
        if (Ancestor<RadioButton>(node) is not null)
            return "RadioButton";
        if (Ancestor<Button>(node) is not null)
            return "Button";
        return "TextBlock";
    }

    private static T? Ancestor<T>(DependencyObject node) where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(node);
        while (current is not null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static Color? BrushColor(Brush? brush) => brush is SolidColorBrush solid ? solid.Color : null;

    private static (Color Color, DependencyObject? Owner) OpaqueBackground(DependencyObject start)
    {
        DependencyObject? current = start;
        while (current is not null)
        {
            var brush = current switch
            {
                Control control => control.Background,
                Border border => border.Background,
                Panel panel => panel.Background,
                TextBlock block => block.Background,
                _ => null
            };
            if (brush is SolidColorBrush solid && solid.Color.A >= 250)
                return (Color.FromRgb(solid.Color.R, solid.Color.G, solid.Color.B), current);
            current = VisualTreeHelper.GetParent(current);
        }

        return (Colors.White, null);
    }

    private static double OpacityUntil(DependencyObject start, DependencyObject? stop)
    {
        double opacity = 1;
        DependencyObject? current = start;
        while (current is not null && !ReferenceEquals(current, stop))
        {
            if (current is UIElement element)
                opacity *= element.Opacity;
            current = VisualTreeHelper.GetParent(current);
        }

        if (stop is UIElement owner)
            opacity *= owner.Opacity;
        return opacity;
    }

    private static Color Blend(Color foreground, Color background, double alpha)
    {
        alpha = Math.Clamp(alpha, 0, 1);
        byte Channel(byte front, byte back) => (byte)Math.Round((front * alpha) + (back * (1 - alpha)));
        return Color.FromRgb(Channel(foreground.R, background.R), Channel(foreground.G, background.G), Channel(foreground.B, background.B));
    }

    private static string Hex(Color color) => color.R.ToString("X2") + color.G.ToString("X2") + color.B.ToString("X2");

    private static void OpenCombos(DependencyObject root)
    {
        Visit(root, node =>
        {
            if (node is ComboBox combo && combo.IsVisible && combo.Items.Count > 0)
                combo.IsDropDownOpen = true;
        });
        Pump();
    }

    private static void CloseCombos(DependencyObject root)
    {
        Visit(root, node =>
        {
            if (node is ComboBox combo)
                combo.IsDropDownOpen = false;
        });
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed record TextSample(string Kind, string Text, Brush Foreground, double Size, FontWeight Weight, DependencyObject Element);
}

[CollectionDefinition("Visual tree", DisableParallelization = true)]
public sealed class VisualTreeCollection;
