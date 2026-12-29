using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QRCoder;

namespace Distractor;

partial class Panel : Window
{
    readonly Settings prefs = State.Read();
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    public Panel()
    {
        InitializeComponent();
        MaxHeight = Math.Max(MinHeight, SystemParameters.WorkArea.Height - 20);
        Power.IsChecked = prefs.Enabled;
        Feedback.Text = "Delay can be set from 0 to 300 seconds.";
        PauseMedia.IsChecked = prefs.Pause;
        Delay.Text = prefs.Delay.ToString();
        Approvals.IsChecked = prefs.Approvals;
        Populate(prefs.Window);
        foreach (var row in new[] { PcModes, PhoneModes })
        {
            var selected = row == PcModes ? prefs.Desktop : prefs.Phone;
            ((RadioButton)row.Children[(int)selected]).IsChecked = true;
            foreach (RadioButton option in row.Children) option.Checked += (_, _) => Describe();
        }
        Describe();
        Activity.Text = State.Activity;
        timer.Tick += (_, _) => { try { Activity.Text = State.Activity; } catch (IOException) {} };
        timer.Start();
        Closed += (_,_) => timer.Stop();
    }

    void Populate(Target? selected)
    {
        var windows = Desktop.Windows().Where(w => !Desktop.IsCodex(w)).OrderBy(w => w.App).ToList();
        Picker.Items.Clear();
        Picker.Items.Add("Alerts only");
        foreach (var w in windows) Picker.Items.Add(w);
        if (selected == null) Picker.SelectedIndex = 0;
        else if (Desktop.Match(selected, windows) is Target match) Picker.SelectedItem = match;
        else { Picker.Items.Add(selected); Picker.SelectedItem = selected; Feedback.Text = "Saved window unavailable. Open it or choose another."; }
    }
    void Refresh(object sender, RoutedEventArgs args) => Populate(Picker.SelectedItem as Target);
    static Mode Selected(UniformGrid row) => (Mode)row.Children.Cast<RadioButton>().ToList().FindIndex(x => x.IsChecked == true);
    void Describe()
    {
        PcHelp.Text = Selected(PcModes) switch {
            Mode.Quiet => "Show a silent banner. Click it to return to Codex.",
            Mode.Abrupt => "Play a sound and bring Codex to the front when it finishes.",
            _ => "Disable window switching, media controls and PC alerts." };
        MobileHelp.Text = Selected(PhoneModes) switch {
            Mode.Quiet => "Send a low-priority notification through ntfy.sh over the internet.",
            Mode.Abrupt => "Send an urgent ntfy.sh alert. Phone settings control sound and vibration.",
            _ => "No phone alerts. Pair Android or iPhone with the ntfy app." };
        PcTest.IsEnabled = Selected(PcModes) != Mode.Off;
        MobileTest.IsEnabled = Selected(PhoneModes) != Mode.Off && prefs.Topic.Length > 0;
    }
    void Save(object sender, RoutedEventArgs args)
    {
        if (!int.TryParse(Delay.Text, out int seconds) || seconds < 0 || seconds > 300)
        { Feedback.Text = "Enter a delay between 0 and 300 seconds."; return; }
        if (Selected(PhoneModes) != Mode.Off && prefs.Topic.Length == 0)
        { Feedback.Text = "Select Set up phone before enabling phone alerts."; return; }
        prefs.Delay = seconds;
        prefs.Enabled = Power.IsChecked == true;
        prefs.Desktop = Selected(PcModes);
        prefs.Phone = Selected(PhoneModes);
        prefs.Approvals = Approvals.IsChecked == true;
        prefs.Pause = PauseMedia.IsChecked == true;
        prefs.Window = Picker.SelectedItem as Target;
        try { State.Save(prefs); Feedback.Text = prefs.Enabled ? "Saved. You can close this window." : "Saved. All automatic actions are off."; }
        catch { Feedback.Text = "Could not save settings. Please try again."; }
    }
    void TestPC(object sender, RoutedEventArgs args)
    {
        bool abrupt = Selected(PcModes) == Mode.Abrupt;
        if (abrupt) System.Media.SystemSounds.Exclamation.Play();
        if (!abrupt || !Desktop.Return(0)) Banner.ShowAlert("Test notification", 0, abrupt, null);
    }
    async void TestPhone(object sender, RoutedEventArgs args)
    {
        MobileTest.IsEnabled = false;
        Feedback.Text = "Sending test…";
        try
        {
            await Phone.Send(prefs with { Phone = Selected(PhoneModes) }, Phone.Test);
            Feedback.Text = "ntfy accepted the test. Check your phone.";
        }
        catch { Feedback.Text = "Test failed. Check internet access and try again."; }
        finally { Describe(); }
    }

    internal static BitmapImage PairingCode(string topic)
    {
        using var data = QRCodeGenerator.GenerateQrCode("ntfy://ntfy.sh/" + topic + "?display=Codex", QRCodeGenerator.ECCLevel.M);
        using var code = new PngByteQRCode(data);
        using var stream = new MemoryStream(code.GetGraphic(8));
        BitmapImage bitmap = new();
        bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit();
        return bitmap;
    }

    void Pair(object sender, RoutedEventArgs args)
    {
        var topic = prefs.Topic.Length == 0 ? Settings.GenerateTopic() : prefs.Topic;
        var panel = new StackPanel { Margin = new Thickness(24,18,24,20) };
        var dialog = new Window { Title = "Set up phone", Width = 466, SizeToContent = SizeToContent.Height,
            Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize,
            MaxHeight = SystemParameters.WorkArea.Height - 20, Background = Brushes.White, FontSize = 14,
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        void Note(string text) => panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,6,0,6) });
        panel.Children.Add(new TextBlock { Text = "Connect with ntfy", Style = (Style)Resources["Heading"] });
        Note("1. Install ntfy on your phone and allow notifications. Use the default server ntfy.sh.");
        Note("2. On Android, scan this code with a compatible scanner. On iPhone or Android, you can also tap + in ntfy and subscribe to the topic below.");
        var image = new Image { Height = 192, Width = 192 };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        panel.Children.Add(image);
        var box = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 15, TextAlignment = TextAlignment.Center, Padding = new Thickness(5) };
        panel.Children.Add(box);
        void Render()
        {
            box.Text = topic;
            image.Source = PairingCode(topic);
        }
        Render();
        Note("Keep this topic private. Anyone with it can read or send alerts. ntfy.sh receives only fixed status messages, never your prompts or answers.");
        Note("3. Use this topic, choose Quiet or Abrupt, send a test and save your settings.");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,8,0,0) };
        panel.Children.Add(row);
        Button ActionButton(string text, RoutedEventHandler click)
        {
            var b = new Button { Content = text, Style = (Style)Resources[typeof(Button)], Margin = new Thickness(0,0,7,0) };
            b.Click += click; row.Children.Add(b); return b;
        }
        ActionButton("Copy", (_,_) => { try { Clipboard.SetText(topic); } catch { box.SelectAll(); } });
        ActionButton("New topic", (_,_) => { topic = Settings.GenerateTopic(); Render(); });
        ActionButton("Use this topic", (_,_) => {
            prefs.Topic = topic;
            if (Selected(PhoneModes) == Mode.Off) ((RadioButton)PhoneModes.Children[1]).IsChecked = true;
            Describe(); Feedback.Text = "Send a test and save to keep this topic."; dialog.Close();
        });
        dialog.ShowDialog();
    }
}

static class Banner
{
    public static void ShowAlert(string message, long origin, bool abrupt, Target? media)
    {
        Show(message, "Return to Codex  →", abrupt, async () =>
        {
            Desktop.Return(origin);
            if (media != null) await Task.WhenAny(Task.Run(() => Desktop.PauseAsync(media)), Task.Delay(1500));
        });
    }

    public static void OfferSwitch(Job job)
    {
        Show("Codex is working", "Switch to chosen window  →", false, () => {
            State.Switch(job, (origin, target) => Desktop.Away(origin, target, true));
            return Task.CompletedTask;
        }, job);
    }

    static void Show(string message, string action, bool abrupt, Func<Task> click, Job? pending = null)
    {
        var area = SystemParameters.WorkArea;
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = message, FontSize = 17, FontWeight = FontWeights.SemiBold });
        content.Children.Add(new TextBlock { Text = action, FontSize = 14, Margin = new Thickness(0,5,0,0) });
        var button = new Button { Content = content, HorizontalContentAlignment = HorizontalAlignment.Left,
            Foreground = Brushes.White, BorderThickness = new Thickness(0), Background = new SolidColorBrush(Color.FromRgb(18,84,74)),
            Padding = new Thickness(20,10,20,10), Cursor = System.Windows.Input.Cursors.Hand };
        var window = new Window { Title = "Codex Distractor", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowActivated = false, Topmost = true, ShowInTaskbar = false, Width = abrupt ? 390 : 285, Height = abrupt ? 108 : 82, Content = button };
        window.Left = abrupt ? area.Left + (area.Width - window.Width)/2 : area.Right - window.Width - 18;
        window.Top = abrupt ? area.Top + (area.Height - window.Height)/2 : area.Bottom - window.Height - 18;
        DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(abrupt ? 15 : 7) };
        timer.Tick += (_,_) => window.Close();
        DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(250) };
        if (pending != null)
        {
            watch.Tick += (_,_) => { if (!State.Pending(pending)) window.Close(); };
            watch.Start();
        }
        window.Closed += (_,_) => { timer.Stop(); watch.Stop(); };
        button.Click += async (_,_) => {
            timer.Stop();
            watch.Stop();
            button.IsEnabled = false;
            await click();
            window.Close();
        };
        timer.Start();
        if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }.Run(window);
        else window.Show();
    }
}
