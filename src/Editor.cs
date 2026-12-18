using System.Windows;
using System.Windows.Controls;
using static TokenMonitor.UI;

namespace TokenMonitor;

sealed partial class Editor : Window
{
    readonly StackPanel body = new() { Margin = new Thickness(22, 16, 22, 20) };
    readonly TextBlock error = Text("", 13, Alert);
    Button save;
    Button? removeButton;
    DockPanel? footer;
    public Account? Result { get; private set; }
    public int? Seconds { get; private set; }

    public Editor(Window owner, string title)
    {
        Owner = owner;
        Title = title;
        Background = Color(Paper);
        Foreground = Color(Ink);
        Width = 416;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        ShowInTaskbar = false;
        Content = body;
        error.TextWrapping = TextWrapping.Wrap;
        error.Margin = new Thickness(0, 10, 0, 0);
        error.Visibility = Visibility.Collapsed;
        save = SaveButton();
    }

    static Button SaveButton()
    {
        var save = Button("Save", "Save changes", () => { });
        save.Background = Color(Primary);
        save.Foreground = Color(White);
        save.Width = 82;
        save.IsDefault = true;
        return save;
    }

    void Field(string label, Control control)
    {
        var text = Text(label, 13, Muted, true);
        text.Margin = new Thickness(0, 10, 0, 5);
        body.Children.Add(text);
        control.Padding = new Thickness(7, 6, 7, 6);
        System.Windows.Automation.AutomationProperties.SetName(control, label);
        body.Children.Add(control);
    }

    void Finish(Action? remove = null)
    {
        var cancel = Button("Cancel", "Cancel", Close);
        cancel.IsCancel = true;
        cancel.Margin = new Thickness(0, 0, 6, 0);
        var buttons = footer = Pair(new Border(), Row(cancel, save));
        if (remove != null)
        {
            var delete = removeButton = Button("Remove", "Remove account", remove);
            delete.Foreground = Color(Alert);
            delete.HorizontalAlignment = HorizontalAlignment.Left;
            buttons.Children.Add(delete);
        }
        buttons.Margin = new Thickness(0, 18, 0, 0);
        body.Children.Add(error);
        body.Children.Add(buttons);
    }

    void Warn(string message)
    {
        error.Text = message;
        error.Visibility = Visibility.Visible;
    }

    public bool RefreshRate(int? interval)
    {
        var manual = new RadioButton
        {
            Content = "Manual only",
            IsChecked = interval == null,
            Margin = new Thickness(0, 6, 0, 12)
        };
        var auto = new RadioButton { Content = "Automatically refresh every", IsChecked = interval != null };
        manual.Foreground = auto.Foreground = Color(Ink);
        body.Children.Add(manual);
        body.Children.Add(auto);
        var value = new TextBox { Text = (interval ?? 60).ToString(), Width = 100, Padding = new Thickness(6), MaxLength = 8 };
        var unit = new ComboBox
        {
            ItemsSource = new[] { "seconds", "minutes" },
            SelectedIndex = 0,
            Width = 120,
            Padding = new Thickness(6),
            Margin = new Thickness(8, 0, 0, 0)
        };
        var row = Row(value, unit);
        row.Margin = new Thickness(17, 10, 0, 8);
        row.IsEnabled = interval != null;
        manual.Checked += (_, _) => row.IsEnabled = false;
        auto.Checked += (_, _) => row.IsEnabled = true;
        body.Children.Add(row);
        body.Children.Add(Text("Choose an interval from 1 second to 1 hour.", 13, Muted));
        save.Click += (_, _) =>
        {
            Seconds = null;
            if (auto.IsChecked == true)
            {
                Seconds = Settings.Interval(value.Text, unit.SelectedIndex == 1);
                if (Seconds == null) { Warn("Enter 1–3600 whole seconds or 1–60 whole minutes."); return; }
            }
            DialogResult = true;
        };
        Finish();
        return ShowDialog() == true;
    }
}
