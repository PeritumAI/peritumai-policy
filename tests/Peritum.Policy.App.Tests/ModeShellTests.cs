using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;

namespace Peritum.Policy.App.Tests;

[Collection("Visual tree")]
public class ModeShellTests
{
    [Fact]
    public void Simple_and_expert_switch_on_every_page_and_explanations_hide_reasons()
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
        var failures = new List<string>();
        var root = Repo.Root();
        var companies = Path.Combine(temp.Path, "companies");
        Directory.CreateDirectory(companies);
        var companyPath = Path.Combine(companies, "c00-testbed.yaml");
        File.Copy(Path.Combine(root, "companies", "c00-testbed.yaml"), companyPath);
        var settings = new WorkspaceSettings
        {
            ContentFolder = Path.Combine(root, "content"),
            CompaniesFolder = companies,
            OutputFolder = Path.Combine(temp.Path, "out"),
            AsOfMode = "fixed",
            FixedAsOf = "2026-10-01",
            ReviewerInitials = "DS",
            Theme = "light",
            Mode = "expert",
            FilePath = Path.Combine(temp.Path, "settings.json")
        };
        var model = new MainViewModel(settings);
        var window = new MainWindow(model) { Width = 1180, Height = 760, Left = 20, Top = 20 };
        try
        {
            window.Show();
            Pump();
            model.Open(companyPath);
            Pump();
            var name = model.Draft!.Map["name"];
            var original = name.Text;
            name.Text = original + " x";

            foreach (var page in new[] { "companies", "editor", "overview", "systems", "frameworks", "policies", "controls", "risks", "review", "library", "settings", "help" })
                Trip(model, window, "expert", page, name.Text, failures);
            Trip(model, window, "simple", "questions", name.Text, failures);
            Trip(model, window, "simple", "overview", name.Text, failures);

            if (name.Text != original + " x")
                failures.Add("Switching mode changed the company name.");
            if (!model.HasCompany || model.Draft is null)
                failures.Add("Switching mode closed the company.");
            name.Text = original;

            model.SetMode("simple");
            model.Navigate("questions");
            Pump();
            if (VisibleText(window).Any(text => text.Contains("guided questions arrive", StringComparison.Ordinal)))
                failures.Add("Questions placeholder is still shown.");
            if (!Shown(window, "WizardProgress") || !Shown(window, "WizardNext") || !Shown(window, "WizardSave"))
                failures.Add("Questions wizard is missing.");
            if (Find(window, "BusinessName") is not TextBox business || business.Text != original)
                failures.Add("Questions wizard did not show the company name.");
            if (model.PageTitle != "Questions")
                failures.Add("Questions title was " + model.PageTitle);
            foreach (var id in new[] { "Editor", "Systems", "Frameworks", "Review", "Library" })
            {
                if (Shown(window, id))
                    failures.Add("Simple mode still shows " + id);
            }

            foreach (var banned in new[] { "SoA", "Roadmap", "Trace" })
            {
                if (Buttons(window).Any(button => AutomationProperties.GetName(button) == banned))
                    failures.Add("Simple mode shows " + banned);
            }

            model.Navigate("overview");
            Pump();
            if (model.PageTitle != "Your policy pack")
                failures.Add("Simple overview title was " + model.PageTitle);
            model.SetMode("expert");
            Pump();
            if (model.Page != "overview" || model.PageTitle != "Overview")
                failures.Add("Expert overview title was " + model.PageTitle);

            model.Navigate("editor");
            Pump();
            if (!Shown(window, "FieldHelp"))
                failures.Add("Editor help text is missing while explanations are on.");

            model.Run();
            Pump();
            if (!model.HasResult)
                failures.Add("Run did not produce a study. " + model.RunSummary);

            var system = model.Systems.FirstOrDefault(item => item.System.Summary.Length > 0);
            var sentence = model.Frameworks.FirstOrDefault(item => item.Item.Sentence.Length > 0)?.Item.Sentence ?? "";
            var risk = model.RiskRows.FirstOrDefault(item => item.Row.Modifiers.Length > 0);
            if (system is null || sentence.Length == 0 || risk is null)
                failures.Add("The study has no reason text to hide.");
            else
            {
                model.SetMode("expert");
                model.ExplanationsOn = true;
                ExpectReasons(model, window, system, sentence, risk, shown: true, failures);
                model.ExplanationsOn = false;
                Pump();
                if (model.ExplanationsToggleText != "Hide explanations")
                    failures.Add("Toggle text while off was " + model.ExplanationsToggleText);
                ExpectReasons(model, window, system, sentence, risk, shown: false, failures);
                model.Navigate("editor");
                Pump();
                if (Shown(window, "FieldHelp"))
                    failures.Add("Editor help text is visible while explanations are off.");
                model.ExplanationsOn = true;
                Pump();
                if (!Shown(window, "FieldHelp"))
                    failures.Add("Editor help text did not return.");
                if (model.ExplanationsToggleText != "Show explanations")
                    failures.Add("Toggle text while on was " + model.ExplanationsToggleText);
            }

            window.Width = 900;
            window.UpdateLayout();
            Pump();
            if (!model.SidebarCollapsed)
                failures.Add("Sidebar did not collapse below 1000 px.");
            if (!Shown(window, "ModeSimple") || !Shown(window, "ModeExpert") || !Shown(window, "Explanations"))
                failures.Add("The switch or explanations toggle is hidden when the sidebar is collapsed.");
            var simple = Find(window, "ModeSimple");
            if (simple is not null)
            {
                var texts = Texts(simple).ToArray();
                if (!texts.Any(text => text == "\uE80F"))
                    failures.Add("Collapsed Simple segment is missing the home icon.");
                if (texts.Any(text => text == "Simple"))
                    failures.Add("Collapsed Simple segment still shows its word.");
            }

            var expert = Find(window, "ModeExpert");
            if (expert is not null && !Texts(expert).Any(text => text == "\uE9D9"))
                failures.Add("Collapsed Expert segment is missing its icon.");

            model.Navigate("settings");
            model.SetMode("simple");
            Pump();
            if (Radio(window, "SettingsModeSimple") is not { IsChecked: true })
                failures.Add("Settings did not mirror Simple mode.");
            model.SetMode("expert");
            Pump();
            if (Radio(window, "SettingsModeExpert") is not { IsChecked: true })
                failures.Add("Settings did not mirror Expert mode.");
            model.ExplanationsOn = false;
            Pump();
            if (Find(window, "SettingsExplanations") is CheckBox box && box.IsChecked != false)
                failures.Add("Settings did not mirror explanations off.");

            var saved = WorkspaceSettings.Load(settings.FilePath);
            if (saved.Mode != "expert" || saved.Explanations)
                failures.Add("Settings file did not round-trip mode=" + saved.Mode + " explanations=" + saved.Explanations);
        }
        finally
        {
            window.Close();
        }

        return failures;
    }

    private static void Trip(MainViewModel model, Window window, string start, string page, string name, List<string> failures)
    {
        model.SetMode(start);
        model.Navigate(page);
        Pump();
        if (model.Page != page)
            failures.Add(start + " could not open " + page + " (landed on " + model.Page + ").");
        if (!Shown(window, "ModeSimple") || !Shown(window, "ModeExpert") || !Shown(window, "Explanations"))
            failures.Add("Switch or explanations toggle missing on " + page + ".");
        var other = start == "simple" ? "expert" : "simple";
        for (var i = 0; i < 2; i++)
        {
            model.SetMode(other);
            Pump();
            var expected = Land(page, other);
            if (model.Page != expected)
                failures.Add(page + " → " + other + " landed on " + model.Page + ".");
            if (model.Draft?.Map["name"].Text != name)
                failures.Add("Company name changed while switching from " + page + ".");
            model.SetMode(start);
            Pump();
            if (model.Page != Land(expected, start))
                failures.Add(page + " did not return via " + start + " (on " + model.Page + ").");
        }
    }

    private static string Land(string page, string mode)
    {
        if (mode == "expert")
            return page == "questions" ? "editor" : page;
        return page switch
        {
            "editor" => "questions",
            "systems" or "frameworks" => "overview",
            "review" => "risks",
            "library" => "settings",
            _ => page
        };
    }

    private static void ExpectReasons(MainViewModel model, Window window, SystemRowModel system, string sentence, RiskRowModel risk, bool shown, List<string> failures)
    {
        model.Navigate("systems");
        system.Open = true;
        Pump();
        if (VisibleText(window).Any(text => text == system.System.Summary) != shown)
            failures.Add("AI system reasons visible=" + !shown);
        if (Shown(window, "Why") != shown)
            failures.Add("Why? visible=" + !shown + " on AI systems.");

        model.Navigate("frameworks");
        Pump();
        if (VisibleText(window).Any(text => text == sentence) != shown)
            failures.Add("Framework reason visible=" + !shown);

        model.Navigate("risks");
        risk.Open = true;
        Pump();
        if (VisibleText(window).Any(text => text == risk.Row.Modifiers) != shown)
            failures.Add("Risk modifiers visible=" + !shown);
        if (risk.Row.Mitigations.Length > 0 && VisibleText(window).Any(text => text == risk.Row.Mitigations) != shown)
            failures.Add("Risk mitigations visible=" + !shown);
    }

    private static RadioButton? Radio(DependencyObject root, string id) => Find(root, id) as RadioButton;

    private static FrameworkElement? Find(DependencyObject root, string id)
    {
        if (root is UIElement element && !element.IsVisible)
            return null;
        if (root is FrameworkElement framework && AutomationProperties.GetAutomationId(framework) == id)
            return framework;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = Find(VisualTreeHelper.GetChild(root, i), id);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static bool Shown(DependencyObject root, string id) => Find(root, id) is not null;

    private static IEnumerable<string> VisibleText(DependencyObject root)
    {
        foreach (var block in TextsOf(root))
        {
            var text = block.Text;
            if (string.IsNullOrWhiteSpace(text))
                text = string.Concat(block.Inlines.OfType<System.Windows.Documents.Run>().Select(run => run.Text));
            if (!string.IsNullOrWhiteSpace(text))
                yield return text;
        }
    }

    private static IEnumerable<string> Texts(DependencyObject root) =>
        TextsOf(root).Select(block => block.Text).Where(text => !string.IsNullOrWhiteSpace(text));

    private static IEnumerable<TextBlock> TextsOf(DependencyObject root)
    {
        if (root is UIElement element && !element.IsVisible)
            yield break;
        if (root is TextBlock block)
            yield return block;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            foreach (var child in TextsOf(VisualTreeHelper.GetChild(root, i)))
                yield return child;
        }
    }

    private static IEnumerable<Button> Buttons(DependencyObject root)
    {
        if (root is UIElement element && !element.IsVisible)
            yield break;
        if (root is Button button)
            yield return button;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            foreach (var child in Buttons(VisualTreeHelper.GetChild(root, i)))
                yield return child;
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
