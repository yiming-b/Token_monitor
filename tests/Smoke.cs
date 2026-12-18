using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Media;
using TokenMonitor;

static class Smoke
{
    // Exercise the actual WPF controls with an isolated local profile.
    public static void Run(string folder)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var path = Path.Combine(folder, "smoke.json");
        var data = Path.Combine(folder, "usage.json");
        void Write(int used) => File.WriteAllText(data, System.Text.Json.JsonSerializer.Serialize(new { five_hour = new { used_percentage = used } }));
        Write(12);
        var settings = new Settings { Seconds = null, Accounts = [new Account(Source.File, "Sample", data)] };
        var window = new MonitorWindow(settings, path) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false };
        window.Show();
        try
        {
            Wait(() => HasText(window, "88%"));
            Write(24);
            Click(window, "Refresh now (F5)");
            Wait(() => HasText(window, "76%"));
            WithDialog(window, "Edit Sample", dialog =>
            {
                Find<TextBox>(dialog).First().Text = "Changed";
                Click(dialog, "Save changes");
            });
            Wait(() => HasText(window, "Changed") && HasText(window, "76%"));
            WithDialog(window, "Refresh settings", dialog =>
            {
                Find<RadioButton>(dialog).Last().IsChecked = true;
                var value = Find<TextBox>(dialog).First();
                value.Text = "3601";
                Click(dialog, "Save changes");
                if (!dialog.IsVisible) throw new Exception("Invalid interval accepted");
                value.Text = "1";
                Click(dialog, "Save changes");
            });
            Write(50);
            Wait(() => HasText(window, "50%"));
            WithDialog(window, "Refresh settings", dialog =>
            {
                Find<RadioButton>(dialog).First().IsChecked = true;
                Click(dialog, "Save changes");
            });
            WithDialog(window, "Add account", dialog =>
            {
                Find<ComboBox>(dialog).First().SelectedIndex = 1;
                if (Find<TextBox>(dialog).First().Text != "ClaudeCode_1") throw new Exception("Missing suggested name");
                Click(dialog, "Cancel");
            });
        }
        catch { Console.WriteLine(string.Join(" | ", Find<TextBlock>(window).Select(b => b.Text))); throw; }
        finally { window.Close(); }
        var saved = Settings.Load(path);
        if (saved.Seconds != null || saved.Accounts.Single().Name != "Changed")
            throw new Exception("Settings failed to save");
        Console.WriteLine("PASS WPF manual refresh, edit, interval validation, automatic polling and account dialog");
    }

    static void WithDialog(Window window, string action, Action<Editor> edit)
    {
        Exception? failure = null;
        window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var dialog = window.OwnedWindows.OfType<Editor>().Single();
            dialog.Opacity = 0;
            try { edit(dialog); }
            catch (Exception e) { failure = e; }
            finally { if (dialog.IsVisible) dialog.Close(); }
        });
        Click(window, action);
        if (failure != null) throw failure;
    }

    static void Wait(Func<bool> condition)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        var stop = DateTime.UtcNow.AddSeconds(4);
        var frame = new DispatcherFrame();
        timer.Tick += (_, _) => { if (condition() || DateTime.UtcNow > stop) frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
        if (!condition()) throw new TimeoutException("Window did not update");
    }

    static void Click(Window window, string tip) => Find<Button>(window).Single(b => (string?)b.ToolTip == tip)
        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    static bool HasText(Window window, string text) => Find<TextBlock>(window).Any(t => t.Text == text);

    static IEnumerable<T> Find<T>(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T item) yield return item;
            foreach (var descendant in Find<T>(child)) yield return descendant;
        }
    }
}
