using System.Windows;
using System.Windows.Automation;
using Peritum.Policy.App.Services;

namespace Peritum.Policy.App.Views;

public partial class WhyWindow : Window
{
    public WhyWindow(string title, IReadOnlyList<string> steps)
    {
        InitializeComponent();
        Title = "Why? " + title;
        Heading.Text = title;
        AutomationProperties.SetName(this, "Why? " + title);
        Steps.ItemsSource = steps.Count == 0
            ? new[] { "This run has no matched rules to show." }
            : steps;
        ThemeService.BindWindow(this);
    }
}
