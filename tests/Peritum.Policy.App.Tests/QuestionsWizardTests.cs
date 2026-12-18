using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.Content.Validation;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.Tests;

[Collection("Visual tree")]
public class QuestionsWizardTests
{
    [Fact]
    public void Bakery_wizard_saves_a_runnable_company()
    {
        var failures = new List<string>();
        Exception? error = null;
        try
        {
            StaApp.Invoke(() => failures.AddRange(AnswerBakery()));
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

    [Fact]
    public void Calisi_wizard_shows_existing_answers()
    {
        var failures = new List<string>();
        Exception? error = null;
        try
        {
            StaApp.Invoke(() => failures.AddRange(ReadCalisi()));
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

    private static List<string> AnswerBakery()
    {
        using var temp = new TempFolder();
        var failures = new List<string>();
        var root = Repo.Root();
        var companies = Path.Combine(temp.Path, "companies");
        Directory.CreateDirectory(companies);
        File.Copy(Path.Combine(root, "companies", "_template.yaml"), Path.Combine(companies, "_template.yaml"));
        var settings = Settings(root, companies, Path.Combine(temp.Path, "out"), Path.Combine(temp.Path, "settings.json"));
        var model = new MainViewModel(settings);
        var window = new MainWindow(model) { Width = 1180, Height = 760, Left = 20, Top = 20 };
        try
        {
            window.Show();
            Pump();
            var path = StudyService.CreateFromTemplate(companies);
            model.Open(path);
            Pump();
            if (model.Draft is null || model.Pack is null)
            {
                failures.Add("The new company or the content pack did not load. " + model.RunSummary);
                return failures;
            }

            Expect(window, "Question 1 of 15", "WizardProgress", failures);
            ExpectQuestion(window, "What is your business called", failures);
            if (Shown(window, "WizardBack"))
                failures.Add("Back is shown on the first question.");
            SetText(window, "BusinessName", "Flour and Co Bakery", failures);
            Pump();
            if (model.Draft.Map["id"].Text != "flour-and-co-bakery")
                failures.Add("Id was not filled from the business name (" + model.Draft.Map["id"].Text + ").");
            SetText(window, "Country", "DE", failures);
            Press(window, "WizardSave", failures);
            Pump();
            if (Find(window, "WizardNote") is not TextBlock saved || !saved.Text.StartsWith("Saved.", StringComparison.Ordinal))
                failures.Add("Save and continue later said: " + (Find(window, "WizardNote") as TextBlock)?.Text);
            var early = File.ReadAllText(path);
            if (!early.Contains("Flour and Co Bakery", StringComparison.Ordinal) || !early.Contains("flour-and-co-bakery", StringComparison.Ordinal))
                failures.Add("The saved file does not contain the bakery name and id.");

            Press(window, "WizardNext", failures);
            Pump();
            if (!Shown(window, "WizardBack"))
                failures.Add("Back is missing after Next.");
            Press(window, "WizardBack", failures);
            Pump();
            ExpectQuestion(window, "What is your business called", failures);
            Press(window, "WizardNext", failures);
            Pump();
            ExpectQuestion(window, "Where are your customers", failures);
            Check(window, "Customers US", false, failures);
            Check(window, "Customers US-NY", false, failures);
            Check(window, "Customers EU", true, failures);

            Next(window, failures);
            ExpectQuestion(window, "How many people work for you", failures);
            SetText(window, "Employees", "6", failures);
            SetText(window, "Turnover", "250000", failures);
            Check(window, "Balance sheet, I don't know", true, failures);

            Next(window, failures);
            ExpectQuestion(window, "What does your business do", failures);
            Check(window, "Sector software_saas", false, failures);
            Check(window, "Sector food", true, failures);
            Choose(window, "Financial firm", "none", failures);

            Next(window, failures);
            ExpectQuestion(window, "public body", failures);
            Choose(window, "Public body", "false", failures);
            Choose(window, "Public service", "false", failures);

            Next(window, failures);
            ExpectQuestion(window, "personal data", failures);
            Choose(window, "Personal data", "true", failures);
            Choose(window, "Sensitive data", "false", failures);
            Choose(window, "Children's data", "false", failures);
            Check(window, "Data subjects US", false, failures);
            Check(window, "Data subjects EU", true, failures);
            SetText(window, "ConsumerRecords", "400", failures);

            Next(window, failures);
            ExpectQuestion(window, "Which AI tools", failures);
            SetText(window, "ToolName", "Counter chat", failures);
            SetText(window, "ToolPurpose", "Answers customer questions about bread and opening hours.", failures);
            Choose(window, "Bought or built", "vendor", failures);
            Choose(window, "Use or plan", "production", failures);
            Choose(window, "Your part", "deployer", failures);
            SetText(window, "Supplier", "Counterbot", failures);

            Next(window, failures);
            ExpectQuestion(window, "decisions about people", failures);
            Check(window, "Decisions employment_recruitment", false, failures);
            Choose(window, "Decision impact", "minor", failures);
            Check(window, "People job_applicants", false, failures);
            Check(window, "People customers", true, failures);
            Choose(window, "Profiling", "false", failures);

            Next(window, failures);
            ExpectQuestion(window, "talk to customers", failures);
            Choose(window, "Talks to customers", "true", failures);
            Choose(window, "Creates images or text", "true", failures);
            Choose(window, "Makes a deepfake", "false", failures);
            Choose(window, "Reads emotions", "false", failures);
            Check(window, "Place workplace", false, failures);
            Check(window, "Place consumer", true, failures);

            Next(window, failures);
            ExpectQuestion(window, "before it affects someone", failures);
            Choose(window, "Person checks first", "review_before_decision", failures);

            Next(window, failures);
            ExpectQuestion(window, "Who is responsible", failures);
            SetText(window, "Role-executive_owner", "Sam Baker", failures);
            SetText(window, "Role-ai_governance_lead", "Sam Baker", failures);
            SetText(window, "Role-dpo", "Ada Flour", failures);
            SetText(window, "Role-ciso", "Noor Oven", failures);

            Next(window, failures);
            ExpectQuestion(window, "safety measures", failures);
            Check(window, "Governance Not yet", true, failures);
            Check(window, "Security Not yet", true, failures);

            Next(window, failures);
            ExpectQuestion(window, "How cautious", failures);
            Check(window, "Careful", true, failures);

            Next(window, failures);
            ExpectQuestion(window, "follow a standard", failures);
            Check(window, "No extra standard", true, failures);

            Next(window, failures);
            ExpectQuestion(window, "Check your answers", failures);
            var summary = string.Join("\n", VisibleText(window));
            if (!summary.Contains("Flour and Co Bakery", StringComparison.Ordinal) || !summary.Contains("Counter chat", StringComparison.Ordinal))
                failures.Add("The summary does not show the bakery or the chatbot.");

            settings.WriteDocx = false;
            settings.WriteXlsx = false;
            settings.WriteHtml = false;
            settings.WriteMarkdown = false;
            settings.WriteJson = true;
            Press(window, "WizardCreate", failures);
            Pump();
            if (!model.HasResult)
                failures.Add("Run did not finish. " + model.RunSummary + " " + model.ValidationBanner + " " + string.Join(" | ", model.ValidationErrors));

            var (company, parseErrors) = StudyService.ReadCompany(path);
            if (parseErrors.Count > 0)
                failures.Add(parseErrors[0].Message);
            var validate = CompanyValidator.Validate(company, model.Pack, "companies/bakery.yaml");
            var ready = CompanyValidator.ReadyToRun(company, model.Pack, "companies/bakery.yaml");
            if (validate.Count > 0)
                failures.Add(validate[0].Message);
            if (ready.Count > 0)
                failures.Add(ready[0].Message);
            if (company.Name != "Flour and Co Bakery" || company.Id != "flour-and-co-bakery")
                failures.Add("Saved identity was " + company.Id + " / " + company.Name);
            if (company.Fictional != true)
                failures.Add("The bakery should stay fictional.");
            if (company.Profile.HqCountry != "DE" || company.Profile.Establishments is not [ "DE" ])
                failures.Add("Country or sites were not saved.");
            if (company.Profile.Employees != 6 || company.Profile.AnnualTurnoverEur != 250000 || company.Profile.BalanceSheetEur is not null)
                failures.Add("Size answers were not saved.");
            if (company.Profile.Sectors is not ["food"] || company.Profile.Markets is not ["EU"])
                failures.Add("Sector or markets were not saved.");
            if (company.Profile.FinancialEntityType != "none" || company.Profile.PublicBody != false || company.Profile.ProvidesPublicService != false)
                failures.Add("Public-body or financial answers were not saved.");
            if (company.Profile.Data is not { PersonalData: true, SpecialCategory: false, Children: false, ConsumerRecordsCount: 400 })
                failures.Add("Personal-data answers were not saved.");
            if (company.Profile.RiskAppetite != "low" || company.Profile.VoluntaryFrameworks is not [])
                failures.Add("Appetite or standards were not saved.");
            if (company.Profile.Roles.GetValueOrDefault("executive_owner") != "Sam Baker" ||
                company.Profile.Roles.GetValueOrDefault("dpo") != "Ada Flour" ||
                company.Profile.Roles.GetValueOrDefault("ciso") != "Noor Oven")
                failures.Add("Roles were not saved.");
            if (company.Controls.Default != "none" || company.Controls.Status.ContainsKey("PAI-GOV-01") || company.Controls.Status.ContainsKey("PAI-SEC-03"))
                failures.Add("Safety measures were not set back to not yet.");
            if (company.AiSystems.Count != 1)
                failures.Add("Expected one tool.");
            else
            {
                var tool = company.AiSystems[0];
                if (tool.Name != "Counter chat" || tool.Origin != "vendor" || tool.Role != "deployer" || tool.Status != "production")
                    failures.Add("The chatbot name, origin, role, or status was not saved.");
                if (tool.Profiling != false || tool.InteractsWithNaturalPersons != true || tool.GeneratesSyntheticContent != true)
                    failures.Add("The chatbot use answers were not saved.");
                if (tool.AnnexIii is not [] || tool.DecisionImpact != "minor" || tool.HumanOversight != "review_before_decision")
                    failures.Add("The chatbot decision answers were not saved.");
                if (tool.AffectedPersons is not ["customers"] || tool.Context is not ["consumer"])
                    failures.Add("The chatbot people or place answers were not saved.");
            }
        }
        finally
        {
            window.Close();
        }

        return failures;
    }

    private static List<string> ReadCalisi()
    {
        using var temp = new TempFolder();
        var failures = new List<string>();
        var root = Repo.Root();
        var companies = Path.Combine(temp.Path, "companies");
        Directory.CreateDirectory(companies);
        var path = Path.Combine(companies, "calisi-hotel.yaml");
        File.Copy(Path.Combine(root, "companies", "calisi-hotel.yaml"), path);
        var before = File.ReadAllText(path);
        var settings = Settings(root, companies, Path.Combine(temp.Path, "out"), Path.Combine(temp.Path, "settings.json"));
        var model = new MainViewModel(settings);
        var window = new MainWindow(model) { Width = 1180, Height = 760, Left = 20, Top = 20 };
        try
        {
            window.Show();
            Pump();
            model.Open(path);
            Pump();
            if (model.Draft is null)
            {
                failures.Add("Calisi Hotel did not open.");
                return failures;
            }

            if (!Shown(window, "FieldHelp"))
                failures.Add("Help text is missing while explanations are on.");
            model.ExplanationsOn = false;
            Pump();
            if (Shown(window, "FieldHelp"))
                failures.Add("Help text is visible while explanations are off.");
            model.ExplanationsOn = true;
            Pump();
            if (!Shown(window, "FieldHelp"))
                failures.Add("Help text did not return.");

            ExpectQuestion(window, "What is your business called", failures);
            if (Find(window, "BusinessName") is not TextBox name || name.Text != "Calisi Hotel")
                failures.Add("Business name was not Calisi Hotel.");
            if (Find(window, "Country") is not TextBox country || country.Text != "RS")
                failures.Add("Country was not RS.");
            if (Find(window, "Sites") is not TextBox sites || sites.Text != "RS")
                failures.Add("Sites were not RS.");

            Next(window, failures);
            if (FindToggle(window, "Customers EU") is not { IsChecked: true } || FindToggle(window, "Customers UK") is not { IsChecked: true })
                failures.Add("Customer markets did not show EU and UK.");

            Next(window, failures);
            if (Find(window, "Employees") is not TextBox employees || employees.Text != "40")
                failures.Add("Employees were not 40.");
            if (Find(window, "Turnover") is not TextBox turnover || turnover.Text != "20000000")
                failures.Add("Turnover was not 20000000.");

            Next(window, failures);
            if (FindToggle(window, "Sector hospitality") is not { IsChecked: true } || FindToggle(window, "Sector real_estate") is not { IsChecked: true })
                failures.Add("Sectors did not show hospitality and real estate.");
            if (FindCombo(window, "Financial firm") is not { } finance || (finance.SelectedValue as string) != "none")
                failures.Add("Financial firm was not No.");

            Next(window, failures);
            if (FindCombo(window, "Public body") is not { } body || (body.SelectedValue as string) != "false")
                failures.Add("Public body was not No.");
            if (FindCombo(window, "Public service") is not { } service || (service.SelectedValue as string) != "false")
                failures.Add("Public service was not No.");

            Next(window, failures);
            if (FindCombo(window, "Personal data") is not { } personal || (personal.SelectedValue as string) != "true")
                failures.Add("Personal data was not Yes.");
            if (FindCombo(window, "Children's data") is not { } children || (children.SelectedValue as string) != "true")
                failures.Add("Children's data was not Yes.");

            Next(window, failures);
            if (Find(window, "ToolName") is not TextBox tool || tool.Text != "Example Rank")
                failures.Add("Tool name was not Example Rank.");
            if (FindCombo(window, "Bought or built") is not { } origin || (origin.SelectedValue as string) != "in_house")
                failures.Add("Origin was not built in-house.");

            Next(window, failures);
            if (FindToggle(window, "Decisions employment_recruitment") is not { IsChecked: true })
                failures.Add("Hiring was not ticked.");
            if (FindCombo(window, "Profiling") is not { } profiling || (profiling.SelectedValue as string) != "true")
                failures.Add("Profiling was not Yes.");

            Next(window, failures);
            if (FindCombo(window, "Talks to customers") is not { } talks || (talks.SelectedValue as string) != "false")
                failures.Add("Talks to customers was not No.");

            Next(window, failures);
            if (FindCombo(window, "Person checks first") is not { } check || (check.SelectedValue as string) != "review_before_decision")
                failures.Add("Human oversight was not a person checking first.");

            Next(window, failures);
            if (Find(window, "Role-executive_owner") is not TextBox owner || owner.Text != "CEO")
                failures.Add("Owner was not CEO.");
            if (Find(window, "Role-ai_governance_lead") is not TextBox lead || lead.Text != "General Manager")
                failures.Add("AI lead was not General Manager.");
            if (Find(window, "Role-dpo") is not TextBox dpo || dpo.Text != "External DPO")
                failures.Add("Data protection contact was not External DPO.");
            if (Find(window, "Role-ciso") is not TextBox ciso || ciso.Text != "CISO")
                failures.Add("IT contact was not CISO.");

            Next(window, failures);
            if (!VisibleText(window).Any(text => text == "Mixed"))
                failures.Add("Mixed safety measures were not shown.");

            Next(window, failures);
            if (FindToggle(window, "Balanced") is not { IsChecked: true })
                failures.Add("Caution was not balanced.");

            Next(window, failures);
            if (FindToggle(window, "ISO 42001") is not { IsChecked: true } ||
                FindToggle(window, "ISO 27001") is not { IsChecked: true } ||
                FindToggle(window, "NIST AI RMF") is not { IsChecked: true })
                failures.Add("Chosen standards were not shown.");

            Next(window, failures);
            var summary = string.Join("\n", VisibleText(window));
            if (!summary.Contains("Calisi Hotel", StringComparison.Ordinal) || !summary.Contains("Example Rank", StringComparison.Ordinal))
                failures.Add("The summary does not show Calisi Hotel or Example Rank.");

            Press(window, "WizardEdit-6", failures);
            Pump();
            ExpectQuestion(window, "Which AI tools", failures);
            Press(window, "WizardAddTool", failures);
            Pump();
            Expect(window, "Question 11 of 19", "WizardProgress", failures);
            Expect(window, "Tool 2 of 2", "WizardToolLabel", failures);
            if (Find(window, "ToolName") is not TextBox added || added.Text.Length > 0)
                failures.Add("The added tool should start without a name.");
            if (FindCombo(window, "Bought or built") is not { } bought || (bought.SelectedValue as string) != "vendor")
                failures.Add("The added tool should start as bought.");
            if (model.Draft.Systems.Count != 2 || model.Draft.Systems[0].Map["name"].Text != "Example Rank")
                failures.Add("Adding a tool changed the existing one.");
            if (File.ReadAllText(path) != before)
                failures.Add("Opening the wizard wrote the Calisi file.");
        }
        finally
        {
            window.Close();
        }

        return failures;
    }

    private static WorkspaceSettings Settings(string root, string companies, string output, string file) => new()
    {
        ContentFolder = Path.Combine(root, "content"),
        CompaniesFolder = companies,
        OutputFolder = output,
        AsOfMode = "fixed",
        FixedAsOf = "2026-10-01",
        ReviewerInitials = "DS",
        Theme = "light",
        Mode = "simple",
        Explanations = true,
        FilePath = file
    };

    private static void Next(Window window, List<string> failures)
    {
        Press(window, "WizardNext", failures);
        Pump();
    }

    private static void ExpectQuestion(Window window, string fragment, List<string> failures)
    {
        if (Find(window, "WizardQuestion") is not TextBlock title || !title.Text.Contains(fragment, StringComparison.Ordinal))
            failures.Add("Question was '" + (Find(window, "WizardQuestion") as TextBlock)?.Text + "', expected to contain '" + fragment + "'.");
    }

    private static void Expect(Window window, string text, string id, List<string> failures)
    {
        if (Find(window, id) is not TextBlock block || block.Text != text)
            failures.Add(id + " was '" + (Find(window, id) as TextBlock)?.Text + "', expected '" + text + "'.");
    }

    private static void SetText(Window window, string id, string value, List<string> failures)
    {
        if (Find(window, id) is not TextBox box)
        {
            failures.Add("Missing text " + id);
            return;
        }

        box.Text = value;
    }

    private static void Check(Window window, string name, bool on, List<string> failures)
    {
        if (FindToggle(window, name) is not ToggleButton box)
        {
            failures.Add("Missing choice " + name);
            return;
        }

        box.IsChecked = on;
    }

    private static void Choose(Window window, string name, string value, List<string> failures)
    {
        if (FindCombo(window, name) is not ComboBox box)
        {
            failures.Add("Missing list " + name);
            return;
        }

        box.SelectedValue = value;
    }

    private static void Press(Window window, string id, List<string> failures)
    {
        if (Find(window, id) is not Button button)
        {
            failures.Add("Missing button " + id);
            return;
        }

        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    private static ToggleButton? FindToggle(DependencyObject root, string name) => FindByName(root, name) as ToggleButton;

    private static ComboBox? FindCombo(DependencyObject root, string name) => FindByName(root, name) as ComboBox;

    private static FrameworkElement? FindByName(DependencyObject root, string name)
    {
        if (root is UIElement element && !element.IsVisible)
            return null;
        if (root is FrameworkElement framework && AutomationProperties.GetName(framework) == name)
            return framework;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var found = FindByName(VisualTreeHelper.GetChild(root, i), name);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static bool Shown(DependencyObject root, string id) => Find(root, id) is not null;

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

    private static IEnumerable<string> VisibleText(DependencyObject root)
    {
        if (root is UIElement element && !element.IsVisible)
            yield break;
        if (root is TextBlock block && !string.IsNullOrWhiteSpace(block.Text))
            yield return block.Text;
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            foreach (var text in VisibleText(VisualTreeHelper.GetChild(root, i)))
                yield return text;
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
