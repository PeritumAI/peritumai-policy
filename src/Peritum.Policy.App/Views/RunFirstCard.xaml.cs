using System.Windows;
using System.Windows.Controls;

namespace Peritum.Policy.App.Views;

public partial class RunFirstCard : UserControl
{
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(RunFirstCard), new PropertyMetadata(""));

    public RunFirstCard()
    {
        InitializeComponent();
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }
}
