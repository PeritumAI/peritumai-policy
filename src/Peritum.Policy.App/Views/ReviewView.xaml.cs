using System.Windows;
using System.Windows.Controls;
using Peritum.Policy.App.ViewModels;

namespace Peritum.Policy.App.Views;

public partial class ReviewView : UserControl
{
    public ReviewView() => InitializeComponent();

    private void OnNeeds(object sender, RoutedEventArgs e) => Tab("needs_review");

    private void OnVerify(object sender, RoutedEventArgs e) => Tab("verify");

    private void OnDiffer(object sender, RoutedEventArgs e) => Tab("disagreement");

    private void Tab(string tab)
    {
        if (DataContext is MainViewModel model)
            model.ReviewTab = tab;
    }
}
