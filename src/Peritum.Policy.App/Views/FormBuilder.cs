using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.Views;

public static class FormBuilder
{
    public static UIElement Fields(IEnumerable<DraftField> fields, ContentPack? pack, MainViewModel? shell = null)
    {
        var panel = new StackPanel();
        string? group = null;
        foreach (var field in fields)
        {
            if (!string.Equals(group, field.Spec.Group, StringComparison.Ordinal))
            {
                group = field.Spec.Group;
                panel.Children.Add(Heading(group));
            }

            panel.Children.Add(Block(field, pack, shell));
        }

        return panel;
    }

    public static UIElement Roles(CompanyDraft draft, MainViewModel? shell = null)
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading("Roles"));
        panel.Children.Add(Help("Names for the roles in the company file. Leave a role empty to omit it.", shell));
        foreach (var role in draft.Roles)
        {
            var box = new TextBox { Margin = new Thickness(0, 0, 0, 8) };
            box.SetBinding(TextBox.TextProperty, new Binding(nameof(RoleDraft.Person))
            {
                Source = role,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            AutomationProperties.SetName(box, role.Label);
            panel.Children.Add(Label(role.Label));
            panel.Children.Add(box);
        }

        return panel;
    }

    private static UIElement Block(DraftField field, ContentPack? pack, MainViewModel? shell)
    {
        var help = FieldCatalog.Help(pack, field.Spec);
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        stack.Children.Add(Label(field.Spec.Label));
        stack.Children.Add(Help(help, shell));
        stack.Children.Add(Input(field, help));
        return stack;
    }

    private static UIElement Input(DraftField field, string help)
    {
        return field.Spec.Kind switch
        {
            FieldKind.Multiline => Text(field, help, multiline: true),
            FieldKind.Number or FieldKind.Date or FieldKind.Text or FieldKind.Comma => Text(field, help, multiline: false),
            FieldKind.Tri => Combo(field, help, [("", "I don't know"), ("true", "Yes"), ("false", "No")]),
            FieldKind.Choice => Combo(field, help, ChoiceItems(field)),
            FieldKind.Multi => Multi(field, help),
            _ => Text(field, help, multiline: false)
        };
    }

    private static TextBox Text(DraftField field, string help, bool multiline)
    {
        var box = new TextBox
        {
            AcceptsReturn = multiline,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 72 : 0,
            Margin = new Thickness(0, 0, 0, 4)
        };
        box.SetBinding(TextBox.TextProperty, new Binding(nameof(DraftField.Text))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(box, field.Spec.Label);
        AutomationProperties.SetHelpText(box, help);
        return box;
    }

    private static ComboBox Combo(DraftField field, string help, IReadOnlyList<(string Value, string Label)> items)
    {
        var box = new ComboBox { DisplayMemberPath = nameof(Choice.Label), SelectedValuePath = nameof(Choice.Value) };
        foreach (var item in items)
            box.Items.Add(new Choice(item.Value, item.Label));
        box.SetBinding(ComboBox.SelectedValueProperty, new Binding(nameof(DraftField.Text))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(box, field.Spec.Label);
        AutomationProperties.SetHelpText(box, help);
        return box;
    }

    private static UIElement Multi(DraftField field, string help)
    {
        var panel = new StackPanel();
        var unknown = new CheckBox { Content = "I don't know", Margin = new Thickness(0, 0, 0, 4) };
        unknown.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(DraftField.Unknown))
        {
            Source = field,
            UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(unknown, field.Spec.Label + ", I don't know");
        panel.Children.Add(unknown);
        var wrap = new WrapPanel();
        foreach (var option in field.Options)
        {
            var check = new CheckBox { Content = option.Label, Margin = new Thickness(0, 0, 16, 4) };
            check.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(OptionToggle.IsOn))
            {
                Source = option,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
            });
            check.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(DraftField.Unknown))
            {
                Source = field,
                Converter = new InvertBoolConverter()
            });
            AutomationProperties.SetName(check, field.Spec.Label + " " + option.Value);
            wrap.Children.Add(check);
        }

        panel.Children.Add(wrap);
        AutomationProperties.SetHelpText(panel, help);
        return panel;
    }

    private static IReadOnlyList<(string Value, string Label)> ChoiceItems(DraftField field)
    {
        var items = new List<(string, string)> { ("", "I don't know") };
        foreach (var value in field.Choices)
            items.Add((value, Chips.Pretty(value)));
        return items;
    }

    private static TextBlock Heading(string text)
    {
        var block = new TextBlock { Text = text, Style = (Style)Application.Current.FindResource("SectionTitle") };
        return block;
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontWeight = FontWeights.SemiBold,
        FontSize = 15,
        Margin = new Thickness(0, 0, 0, 2)
    };

    private static TextBlock Help(string text, MainViewModel? shell)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 12,
            Margin = new Thickness(0, 0, 0, 4),
            TextWrapping = TextWrapping.Wrap
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        AutomationProperties.SetAutomationId(block, "FieldHelp");
        if (shell is not null)
        {
            block.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(MainViewModel.ShowExplanations))
            {
                Source = shell,
                Converter = new BoolVisibilityConverter()
            });
        }

        return block;
    }

    private sealed class Choice(string value, string label)
    {
        public string Value { get; } = value;
        public string Label { get; } = label;
    }
}

public sealed class InvertBoolConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture) => value is not true;
}
