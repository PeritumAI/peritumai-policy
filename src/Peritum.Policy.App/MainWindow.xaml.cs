using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Peritum.Policy.App.Services;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.Core.Text;

namespace Peritum.Policy.App;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel model)
    {
        InitializeComponent();
        ViewModel = model;
        DataContext = model;
        Language = System.Windows.Markup.XmlLanguage.GetLanguage("en-US");
        ThemeService.BindWindow(this);
        Mark.Source = IconRaster.Bitmap(32, small: false);
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(MainViewModel.Page) or nameof(MainViewModel.IsSimpleMode))
                MarkActive();
        };
        MarkActive();
        if (IconRaster.Bitmap(32, false) is { } icon)
            Icon = icon;
    }

    public MainViewModel ViewModel { get; }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var collapse = ActualWidth < 1000;
        SidebarColumn.Width = new GridLength(collapse ? 96 : 240);
        ViewModel.SidebarCollapsed = collapse;
    }

    private void OnExport(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.ContextMenu is not ContextMenu menu)
            return;
        menu.DataContext = DataContext;
        menu.PlacementTarget = button;
        menu.IsOpen = true;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (App.UiTestHost || !ViewModel.Dirty)
            return;
        var choice = MessageBox.Show(
            "Save changes to the company file?",
            OutputCopy.Product,
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);
        if (choice == MessageBoxResult.Cancel)
        {
            e.Cancel = true;
            return;
        }

        if (choice == MessageBoxResult.Yes && !ViewModel.Save())
            e.Cancel = true;
    }

    private void MarkActive()
    {
        Set(CompaniesNav, "companies");
        Set(EditorNav, "editor");
        Set(OverviewNav, "overview");
        Set(SystemsNav, "systems");
        Set(FrameworksNav, "frameworks");
        Set(PoliciesNav, "policies");
        Set(ControlsNav, "controls");
        Set(RisksNav, "risks");
        Set(ReviewNav, "review");
        Set(LibraryNav, "library");
        Set(SettingsNav, "settings");
        Set(HelpNav, "help");
        Set(SimpleCompaniesNav, "companies");
        Set(QuestionsNav, "questions");
        Set(PackNav, "overview");
        Set(SimplePoliciesNav, "policies");
        Set(SimpleControlsNav, "controls");
        Set(SimpleRisksNav, "risks");
        Set(SimpleHelpNav, "help");
        Set(SimpleSettingsNav, "settings");
    }

    private void Set(Button button, string page) =>
        button.Tag = ViewModel.Page == page ? "Active" : null;
}
