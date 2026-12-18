using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Peritum.Policy.App.ViewModels;
using Peritum.Policy.Core.Model;

namespace Peritum.Policy.App.Views;

public partial class CompanyEditorView : UserControl
{
    private MainViewModel? _model;
    private CompanyDraft? _watched;
    private string _built = "";

    public CompanyEditorView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Hook();
        IsVisibleChanged += (_, _) => { if (IsVisible) Rebuild(); };
    }

    private void Hook()
    {
        if (_model is not null)
            _model.PropertyChanged -= OnModel;
        _model = DataContext as MainViewModel;
        if (_model is null)
            return;
        _model.PropertyChanged += OnModel;
        Errors.ItemsSource = _model.ValidationErrors;
        Watch(_model.Draft);
        Rebuild();
    }

    private void Watch(CompanyDraft? draft)
    {
        if (_watched is not null)
            _watched.Overrides.CollectionChanged -= OnOverrides;
        _watched = draft;
        if (_watched is not null)
            _watched.Overrides.CollectionChanged += OnOverrides;
    }

    private void OnOverrides(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (_model?.EditorTab == "risks")
        {
            _built = "";
            Rebuild();
        }
    }

    private void OnModel(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Draft))
            Watch(_model?.Draft);
        if (e.PropertyName is nameof(MainViewModel.Draft) or nameof(MainViewModel.EditorTab) or nameof(MainViewModel.SelectedSystem))
            Rebuild();
        if (e.PropertyName is nameof(MainViewModel.Dirty) or nameof(MainViewModel.ValidationBanner))
            PaintChrome();
    }

    private void OnProfile(object sender, RoutedEventArgs e) => SetTab("profile");
    private void OnSystems(object sender, RoutedEventArgs e) => SetTab("systems");
    private void OnControls(object sender, RoutedEventArgs e) => SetTab("controls");
    private void OnRisks(object sender, RoutedEventArgs e) => SetTab("risks");

    private void SetTab(string tab)
    {
        if (_model is not null)
            _model.EditorTab = tab;
    }

    private void PaintChrome()
    {
        if (_model is null)
            return;
        var open = _model.Draft is not null;
        Empty.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Chrome.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        SaveBar.Visibility = _model.Dirty ? Visibility.Visible : Visibility.Collapsed;
        Banner.Visibility = _model.ValidationBanner.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        BannerText.Text = _model.ValidationBanner;
    }

    private void Rebuild()
    {
        PaintChrome();
        if (_model?.Draft is not { } draft)
        {
            Body.Content = null;
            _built = "";
            return;
        }

        var key = _model.EditorTab + "|" + draft.GetHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (_model.EditorTab == "systems")
            key += "|" + (_model.SelectedSystem?.GetHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "");
        if (key == _built && Body.Content is not null && _model.EditorTab != "risks")
            return;
        _built = key;
        Body.Content = _model.EditorTab switch
        {
            "systems" => Systems(draft),
            "controls" => Controls(draft),
            "risks" => Risks(draft),
            _ => Profile(draft)
        };
    }

    private UIElement Profile(CompanyDraft draft)
    {
        var panel = new StackPanel();
        panel.Children.Add(FormBuilder.Fields(draft.Fields, _model?.Pack, _model));
        panel.Children.Add(FormBuilder.Roles(draft, _model));
        return panel;
    }

    private UIElement Systems(CompanyDraft draft)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var left = new DockPanel { Margin = new Thickness(0, 0, 12, 0) };
        var add = new Button { Content = "Add system", Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left };
        add.SetBinding(Button.CommandProperty, new System.Windows.Data.Binding(nameof(MainViewModel.AddSystemCommand)) { Source = _model });
        AutomationProperties.SetName(add, "Add system");
        DockPanel.SetDock(add, Dock.Top);
        left.Children.Add(add);
        var remove = new Button { Content = "Remove this system", Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        remove.SetBinding(Button.CommandProperty, new System.Windows.Data.Binding(nameof(MainViewModel.RemoveSystemCommand)) { Source = _model });
        AutomationProperties.SetName(remove, "Remove this system");
        DockPanel.SetDock(remove, Dock.Bottom);
        left.Children.Add(remove);
        var list = new ListBox { ItemsSource = draft.Systems, DisplayMemberPath = nameof(SystemDraft.ListLabel) };
        list.SelectedItem = _model?.SelectedSystem;
        list.SelectionChanged += (_, _) =>
        {
            if (_model is not null && !ReferenceEquals(_model.SelectedSystem, list.SelectedItem))
                _model.SelectedSystem = list.SelectedItem as SystemDraft;
        };
        AutomationProperties.SetName(list, "AI systems");
        left.Children.Add(list);
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var right = new StackPanel();
        right.Children.Add(Note("Unknown is allowed. Where a fact is empty, the run can mark the system as needs review."));
        if (_model?.SelectedSystem is { } system)
            right.Children.Add(FormBuilder.Fields(system.Fields, _model.Pack, _model));
        else
            right.Children.Add(Note("Add a system to edit it.", explanation: false));
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    private UIElement Controls(CompanyDraft draft)
    {
        var panel = new StackPanel();
        panel.Children.Add(Label("Default for controls without their own status"));
        var fallback = new ComboBox { Margin = new Thickness(0, 0, 0, 12) };
        fallback.Items.Add(new ComboPick("", "I don't know"));
        fallback.Items.Add(new ComboPick("none", "None"));
        fallback.Items.Add(new ComboPick("partial", "Partial"));
        fallback.Items.Add(new ComboPick("implemented", "Implemented"));
        fallback.DisplayMemberPath = nameof(ComboPick.Label);
        fallback.SelectedValuePath = nameof(ComboPick.Value);
        fallback.SelectedValue = draft.DefaultStatus;
        fallback.SelectionChanged += (_, _) =>
        {
            if (fallback.SelectedValue is string value && !string.Equals(value, draft.DefaultStatus, StringComparison.Ordinal))
            {
                draft.SetDefault(value);
                _built = "";
                Rebuild();
            }
        };
        AutomationProperties.SetName(fallback, "Default control status");
        panel.Children.Add(fallback);

        var pack = _model?.Pack;
        if (pack is null)
        {
            panel.Children.Add(Note("Load a content pack to edit controls.", explanation: false));
            return panel;
        }

        // One section per domain. Rows are built when a section opens: building all 169 rows at once froze the window
        // for a second or more, which looked like the tab did nothing (2026-10-19). The header is an app-styled button
        // because the stock Expander keeps a light grey header in dark mode.
        panel.Children.Add(Note("Open a domain to set the status of its controls."));
        foreach (var group in pack.Controls.GroupBy(item => item.Domain).OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            var controls = group.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray();
            var ids = controls.Select(item => item.Id).ToArray();
            var domain = group.Key;
            var rows = new StackPanel { Margin = new Thickness(16, 8, 0, 8), Visibility = Visibility.Collapsed };
            var toggle = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 6),
                Tag = "domain-section",
            };
            AutomationProperties.SetName(toggle, Chips.Pretty(domain) + " controls");
            void Show(bool open)
            {
                toggle.Content = (open ? "▾  " : "▸  ") + DomainHeader(draft, domain, ids);
                if (open && rows.Children.Count == 0)
                {
                    rows.Children.Add(Bulk(draft, ids));
                    foreach (var control in controls)
                        rows.Children.Add(ControlRow(draft, control));
                }

                rows.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            }

            toggle.Click += (_, _) =>
            {
                var open = rows.Visibility != Visibility.Visible;
                if (open)
                    _openDomains.Add(domain);
                else
                    _openDomains.Remove(domain);
                Show(open);
            };
            Show(_openDomains.Contains(domain));
            panel.Children.Add(toggle);
            panel.Children.Add(rows);
        }

        return panel;
    }

    private readonly HashSet<string> _openDomains = new(StringComparer.Ordinal);

    private static string DomainHeader(CompanyDraft draft, string domain, IReadOnlyList<string> ids)
    {
        var implemented = ids.Count(id => draft.Effective(id) == "implemented");
        var partial = ids.Count(id => draft.Effective(id) == "partial");
        return $"{Chips.Pretty(domain)} · {ids.Count} controls · {implemented} implemented, {partial} partial, {ids.Count - implemented - partial} none";
    }

    private UIElement Bulk(CompanyDraft draft, string[] ids)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        bar.Children.Add(new TextBlock { Text = "Set this domain", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        foreach (var (value, label) in new[] { ("none", "None"), ("partial", "Partial"), ("implemented", "Implemented") })
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 0, 8, 0) };
            var status = value;
            button.Click += (_, _) =>
            {
                draft.SetDomain(ids, status);
                _built = "";
                Rebuild();
            };
            AutomationProperties.SetName(button, "Set domain to " + label);
            bar.Children.Add(button);
        }

        return bar;
    }

    private UIElement ControlRow(CompanyDraft draft, Peritum.Policy.Core.Model.Control control)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = control.Id, FontFamily = new System.Windows.Media.FontFamily("Cascadia Mono, Consolas"), FontSize = 12 });
        text.Children.Add(new TextBlock { Text = control.Title, TextWrapping = TextWrapping.Wrap });
        Grid.SetColumn(text, 0);
        grid.Children.Add(text);
        var modes = new StackPanel { Orientation = Orientation.Horizontal };
        var effective = draft.Effective(control.Id);
        foreach (var (value, label) in new[] { ("none", "None"), ("partial", "Partial"), ("implemented", "Implemented") })
        {
            var radio = new RadioButton
            {
                Content = label,
                GroupName = "status-" + control.Id,
                IsChecked = string.Equals(effective, value, StringComparison.Ordinal),
                Margin = new Thickness(0, 0, 12, 0)
            };
            var status = value;
            radio.Checked += (_, _) =>
            {
                if (radio.IsChecked == true)
                    draft.SetStatus(control.Id, status);
            };
            AutomationProperties.SetName(radio, control.Title + " " + label);
            modes.Children.Add(radio);
        }

        Grid.SetColumn(modes, 1);
        grid.Children.Add(modes);
        return grid;
    }

    private UIElement Risks(CompanyDraft draft)
    {
        var panel = new StackPanel();
        var add = new Button { Content = "Add override", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) };
        add.SetBinding(Button.CommandProperty, new System.Windows.Data.Binding(nameof(MainViewModel.AddOverrideCommand)) { Source = _model });
        AutomationProperties.SetName(add, "Add override");
        panel.Children.Add(add);
        panel.Children.Add(Note("The engine score is read-only. A reason is required. RSK-LEGAL-00 cannot be scored downward, and its decision can only be avoid."));
        foreach (var item in draft.Overrides)
            panel.Children.Add(OverrideRow(draft, item));
        return panel;
    }

    private UIElement OverrideRow(CompanyDraft draft, OverrideDraft item)
    {
        var box = new Border
        {
            Margin = new Thickness(0, 0, 0, 12),
            Padding = new Thickness(12),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8)
        };
        box.SetResourceReference(Border.BackgroundProperty, "Card");
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        var stack = new StackPanel();
        stack.Children.Add(Label("Risk"));
        stack.Children.Add(RiskCombo(item));
        stack.Children.Add(Label("System"));
        stack.Children.Add(SystemCombo(draft, item));
        var engine = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };
        engine.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        engine.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(nameof(OverrideDraft.EngineText)) { Source = item });
        stack.Children.Add(engine);
        stack.Children.Add(Label("Your inherent likelihood and impact"));
        stack.Children.Add(Pair(item, nameof(OverrideDraft.InherentLikelihood), nameof(OverrideDraft.InherentImpact), "Inherent"));
        stack.Children.Add(Label("Your residual likelihood and impact"));
        stack.Children.Add(Pair(item, nameof(OverrideDraft.ResidualLikelihood), nameof(OverrideDraft.ResidualImpact), "Residual"));
        stack.Children.Add(Label("Decision"));
        stack.Children.Add(DecisionCombo(item));
        stack.Children.Add(Label("Reason"));
        stack.Children.Add(BindBox(item, nameof(OverrideDraft.Reason), "Reason", multiline: true));
        stack.Children.Add(Label("Reviewer"));
        stack.Children.Add(BindBox(item, nameof(OverrideDraft.Reviewer), "Reviewer", multiline: false));
        stack.Children.Add(Label("Date"));
        stack.Children.Add(BindBox(item, nameof(OverrideDraft.Date), "Date", multiline: false));
        var remove = new Button { Content = "Remove override", HorizontalAlignment = HorizontalAlignment.Left };
        remove.SetBinding(Button.CommandProperty, new System.Windows.Data.Binding(nameof(MainViewModel.RemoveOverrideCommand)) { Source = _model });
        remove.CommandParameter = item;
        AutomationProperties.SetName(remove, "Remove override");
        stack.Children.Add(remove);
        box.Child = stack;
        return box;
    }

    private ComboBox RiskCombo(OverrideDraft item)
    {
        var box = new ComboBox();
        if (_model?.Pack is not null)
        {
            foreach (var risk in _model.Pack.Risks.OrderBy(risk => risk.Id, StringComparer.Ordinal))
                box.Items.Add(risk.Id);
        }

        box.SetBinding(ComboBox.TextProperty, new System.Windows.Data.Binding(nameof(OverrideDraft.Risk))
        {
            Source = item,
            UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
        });
        box.IsEditable = true;
        AutomationProperties.SetName(box, "Risk");
        return box;
    }

    private ComboBox SystemCombo(CompanyDraft draft, OverrideDraft item)
    {
        var box = new ComboBox { IsEditable = true };
        box.Items.Add("");
        foreach (var system in draft.Systems)
            box.Items.Add(system.Map["id"].Text);
        box.SetBinding(ComboBox.TextProperty, new System.Windows.Data.Binding(nameof(OverrideDraft.System))
        {
            Source = item,
            UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(box, "System");
        AutomationProperties.SetHelpText(box, "Leave empty for an organisation risk.");
        return box;
    }

    private ComboBox DecisionCombo(OverrideDraft item)
    {
        var box = new ComboBox();
        box.Items.Add("");
        foreach (var decision in Schema.RiskDecisions)
            box.Items.Add(decision);
        box.SetBinding(ComboBox.TextProperty, new System.Windows.Data.Binding(nameof(OverrideDraft.Decision))
        {
            Source = item,
            UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
        });
        box.IsEditable = true;
        AutomationProperties.SetName(box, "Decision");
        return box;
    }

    private static UIElement Pair(OverrideDraft item, string likelihood, string impact, string label)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var left = BindBox(item, likelihood, label + " likelihood", false);
        var right = BindBox(item, impact, label + " impact", false);
        right.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private static TextBox BindBox(OverrideDraft item, string property, string name, bool multiline)
    {
        var box = new TextBox
        {
            AcceptsReturn = multiline,
            MinHeight = multiline ? 64 : 0,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Margin = new Thickness(0, 0, 0, 8)
        };
        box.SetBinding(TextBox.TextProperty, new System.Windows.Data.Binding(property)
        {
            Source = item,
            UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
        });
        AutomationProperties.SetName(box, name);
        return box;
    }

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 0, 0, 4)
    };

    private TextBlock Note(string text, bool explanation = true)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 0, 0, 8) };
        block.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
        if (explanation)
        {
            AutomationProperties.SetAutomationId(block, "FieldHelp");
            if (_model is not null)
            {
                block.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(nameof(MainViewModel.ShowExplanations))
                {
                    Source = _model,
                    Converter = new BoolVisibilityConverter()
                });
            }
        }

        return block;
    }

    private sealed class ComboPick(string value, string label)
    {
        public string Value { get; } = value;
        public string Label { get; } = label;
    }
}
