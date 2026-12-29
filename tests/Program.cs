using System.IO;
using System.Net.Http;
using System.Net;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Distractor;

sealed class Receiver : HttpMessageHandler
{
    public int Calls;
    public string? Priority, Url, Text;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        Calls++;
        Priority = request.Headers.GetValues("Priority").Single();
        Url = request.RequestUri!.AbsoluteUri;
        Text = await request.Content!.ReadAsStringAsync(token);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

class Test
{
    static int passed;
    static void Check(bool result, string label)
    {
        if (!result) throw new Exception(label);
        Console.WriteLine($"PASS {++passed}  {label}");
    }
    static void Render(FrameworkElement panel, string name)
    {
        panel.Measure(new Size(630, 704));
        panel.Arrange(new Rect(0, 0, 630, 704));
        panel.UpdateLayout();
        var image = new RenderTargetBitmap((int)panel.ActualWidth, (int)panel.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(panel);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(name + ".png");
        encoder.Save(file);
    }

    [STAThread]
    static void Main()
    {
        var root = Directory.CreateTempSubdirectory("Distractor-tests-");
        State.Root = root.FullName;
        Target browser = new(42, 123, "brave", "Test tab"), other = new(43, 123, "brave", "Other tab");
        var s = new Settings { Window = browser, Delay = 10 };
        State.Save(s);
        Check(State.Read() == s, "settings round trip");
        Check(Desktop.Windows().Count > 0, "Windows enumeration");
        Check(Desktop.Match(browser, [browser with {Title="Changed"}, other])?.Handle == 42, "tab title changes");
        Check(Desktop.Match(browser, [other,other with {Handle=44}]) == null, "ambiguous app skipped");
        Check(Desktop.Match(browser,[other]) == other, "single reopened window");
        Check(Desktop.MatchesApp("Brave", "brave") && !Desktop.MatchesApp("Spotify", "brave"), "media app filter");
        Desktop.PauseAsync(new Target(0,0,"NoSuchAppForTest","")).GetAwaiter().GetResult();

        Job? Event(string kind, string id="1") => State.Receive(
            $$"""{"session_id":"a","turn_id":"{{id}}","hook_event_name":"{{kind}}","prompt":"private words"}""", 123);
        Job Start(string id="1") => Event("UserPromptSubmit",id)!;
        int activations = 0;
        void Switch(Job job) => State.Switch(job, (origin,target) => { activations++; return target; });
        var first = Start();
        Check(!Directory.GetFiles(State.Root).Any(path=>File.ReadAllText(path).Contains("private words")), "no stored prompts");
        Check(Event("Stop") != null && Event("Stop") == null, "one completion per turn");
        Switch(first);
        Check(activations == 0, "short turn cancels pending switch");
        var cancelled = Start();
        Event("Interrupt");
        Switch(cancelled);
        Check(activations == 0, "interrupt cancels switch");
        var retry = Start();
        Check(!State.Switch(retry, (_,_) => null, true) && State.Pending(retry), "offer manual switch if Windows blocks focus");
        Event("Stop");
        Check(!State.Pending(retry), "withdraw switch offer when done");
        var a = Start(); var b = Start("2");
        Event("PermissionRequest");
        Switch(a); Switch(b); Switch(b);
        Check(activations == 1, "approval cancels only the matching pending switch");
        Check(Event("Stop","2")!.Turn.Away == browser && Event("Stop")!.Turn.Away == null, "independent turns");
        var c = Start();
        State.Save(s with { Enabled=false });
        Switch(c);
        Check(Event("Stop")==null && Event("UserPromptSubmit")==null && activations==1, "global off cancels actions");
        State.Save(s with {Desktop=Mode.Off});
        Check(Event("UserPromptSubmit")==null && Event("Stop")==null, "both devices off");
        var paired = s with { Desktop=Mode.Off, Phone=Mode.Quiet, Topic=Settings.GenerateTopic(), Approvals=false };
        State.Save(paired);
        Check(Event("UserPromptSubmit")==null && Event("PermissionRequest")==null && Event("Stop") != null, "phone only, no approvals");
        foreach (Mode mode in Enum.GetValues<Mode>())
        {
            var fake = new Receiver();
            Phone.Send(paired with {Phone=mode},Phone.Done,fake).GetAwaiter().GetResult();
            Check(mode==Mode.Off ? fake.Calls==0 : fake.Calls==1 && fake.Url=="https://ntfy.sh/"+paired.Topic
                && fake.Priority==(mode==Mode.Abrupt?"5":"2") && fake.Text==Phone.Done,"phone "+mode);
        }
        try { Phone.Send(paired,"private words",new Receiver()).GetAwaiter().GetResult(); throw new Exception(); }
        catch (ArgumentException) { Check(true, "reject arbitrary phone content"); }
        State.Save(new Settings());
        var app = new Application();
        var panel = new Panel();
        Check(Panel.PairingCode(paired.Topic).PixelWidth > 190, "generate Android pairing QR");
        Render((FrameworkElement)panel.Content,".test-panel");
        Check(panel.PcTest.IsEnabled && !panel.MobileTest.IsEnabled, "UI defaults");
        ((System.Windows.Controls.RadioButton)panel.PhoneModes.Children[2]).IsChecked=true;
        Check(panel.MobileHelp.Text.Contains("urgent") && !panel.MobileTest.IsEnabled, "pair before sending");
        panel.Close();
        root.Delete(true);
    }
}
