using System.Windows;
using System.Windows.Controls;
using Peritum.Policy.App.ViewModels;

namespace Peritum.Policy.App.Views;

public partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        Loaded += (_, _) => ShowTab();
    }

    private void Hook()
    {
        if (DataContext is MainViewModel model)
        {
            model.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(MainViewModel.LibraryTab))
                    ShowTab();
            };
            ShowTab();
        }
    }

    private void OnFrameworks(object sender, RoutedEventArgs e) => Set("frameworks");
    private void OnControls(object sender, RoutedEventArgs e) => Set("controls");
    private void OnCrosswalk(object sender, RoutedEventArgs e) => Set("crosswalk");
    private void OnRisks(object sender, RoutedEventArgs e) => Set("risks");
    private void OnQueue(object sender, RoutedEventArgs e) => Set("queue");
    private void OnLaw(object sender, RoutedEventArgs e) => Set("law");

    private void Set(string tab)
    {
        if (DataContext is MainViewModel model)
            model.LibraryTab = tab;
    }

    private void ShowTab()
    {
        if (DataContext is not MainViewModel model)
            return;
        FrameworkList.Visibility = model.LibraryTab == "frameworks" ? Visibility.Visible : Visibility.Collapsed;
        ControlList.Visibility = model.LibraryTab == "controls" ? Visibility.Visible : Visibility.Collapsed;
        CrossGrid.Visibility = model.LibraryTab == "crosswalk" ? Visibility.Visible : Visibility.Collapsed;
        RiskList.Visibility = model.LibraryTab == "risks" ? Visibility.Visible : Visibility.Collapsed;
        QueuePanel.Visibility = model.LibraryTab == "queue" ? Visibility.Visible : Visibility.Collapsed;
        LawPanel.Visibility = model.LibraryTab == "law" ? Visibility.Visible : Visibility.Collapsed;
    }
}
