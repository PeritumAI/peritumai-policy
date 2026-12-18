using System.Windows;
using System.Windows.Controls;
using Peritum.Policy.App.Services;

namespace Peritum.Policy.App.Views;

public partial class HelpView : UserControl
{
    public HelpView()
    {
        InitializeComponent();
        Loaded += (_, _) => Mark.Source = IconRaster.Bitmap(64, small: false);
    }

    private void OnSite(object sender, RoutedEventArgs e) => ShellLaunch.Browse("https://peritumai.com");
}
