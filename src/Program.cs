using System.ComponentModel;
using System.Text;
using System.Media;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;

namespace Distractor;

static class Phone
{
    public const string Done = "Codex finished your prompt.";
    public const string Approval = "Codex needs your approval.";
    public const string Test = "Your Codex phone alerts are working.";
    public static async Task Send(Settings s, string message, HttpMessageHandler? handler = null)
    {
        if (s.Phone == Mode.Off) return;
        if (!Regex.IsMatch(s.Topic, @"\Acd-[a-f0-9]{32}\z")) throw new InvalidDataException();
        if (message is not (Done or Approval or Test)) throw new ArgumentException();
        using HttpClient client = new(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
        client.Timeout = TimeSpan.FromSeconds(8);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://ntfy.sh/" + s.Topic);
        request.Headers.Add("Priority", s.Phone == Mode.Abrupt ? "5" : "2");
        request.Headers.Add("Title", "Codex Distractor");
        request.Content = new StringContent(message);
        using var response = await client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args is ["hook"])
            {
                var job = State.Receive(Console.In.ReadToEnd(), Desktop.Origin());
                if (job != null) StartWorker(job);
            }
            else if (args is ["worker", var data])
            {
                var job = JsonSerializer.Deserialize<Job>(Convert.FromBase64String(data))!;
                if (Regex.IsMatch(job.Key, @"\A[A-F0-9]{64}\.turn\z")) Work(job);
            }
            else if (args.Length == 0)
            {
                new Application().Run(new Panel());
            }
            else return 1;
            return 0;
        }
        catch (Exception ex)
        {
            State.Status("Could not complete action (" + ex.GetType().Name + ")");
            if (args.Length == 0) MessageBox.Show("Could not open settings. " + ex.Message, "Codex Distractor");
            return args.Length == 0 ? 1 : 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct StartupInfo
    {
        public int Size;
        public nint Reserved, Desktop, Title;
        public int X, Y, Width, Height, XChars, YChars, Fill, Flags;
        public short ShowWindow, ReservedSize;
        public nint ReservedData, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo
    {
        public nint Process, Thread;
        public int ProcessId, ThreadId;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string application, StringBuilder command, nint processAttributes,
        nint threadAttributes, bool inheritHandles, uint flags, nint environment, string directory,
        ref StartupInfo startup, out ProcessInfo info);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(nint handle);

    static void StartWorker(Job job)
    {
        // Even non-standard pipes inherited from PowerShell can keep the Codex
        // hook open. Start the same executable without sharing any handles.
        // The worker needs only the app name for media controls, never a title.
        if (job.Turn.Away is Target away)
            job = job with { Turn = job.Turn with { Away = away with { Title = "" } } };
        string data = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(job));
        string path = Environment.ProcessPath!;
        var command = new StringBuilder($"\"{path}\" worker {data}");
        var startup = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
        if (!CreateProcessW(path, command, 0, 0, false, 0, 0, AppContext.BaseDirectory, ref startup, out var info))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        CloseHandle(info.Thread);
        CloseHandle(info.Process);
    }

    static void Work(Job job)
    {
        var s = State.Read();
        if (!s.Enabled) return;
        if (job.Kind == "UserPromptSubmit")
        {
            var remaining = new DateTime(job.Turn.Started, DateTimeKind.Utc).AddSeconds(Math.Clamp(s.Delay, 0, 300)) - DateTime.UtcNow;
            if (remaining > TimeSpan.Zero) Thread.Sleep((int)Math.Min(remaining.TotalMilliseconds, 300000));
            if (!State.Switch(job, (origin, target) => Desktop.Away(origin, target), true))
            {
                if (s.Window != null && Desktop.Origin() == job.Turn.Origin && Desktop.Match(s.Window, Desktop.Windows()) != null)
                    Banner.OfferSwitch(job);
                State.Switch(job, (_, _) => null);
            }
            return;
        }
        bool approval = job.Kind == "PermissionRequest";
        bool cancelled = job.Kind == "Interrupt";
        if (approval && !s.Approvals) return;
        string message = approval ? Phone.Approval : Phone.Done;
        var push = cancelled ? Task.CompletedTask : Phone.Send(s, message);
        if (s.Desktop != Mode.Off && (!cancelled || job.Turn.Away != null))
        {
            bool abrupt = s.Desktop == Mode.Abrupt;
            if (abrupt && !cancelled) SystemSounds.Exclamation.Play();
            bool returned = abrupt && Desktop.Return(job.Turn.Origin);
            if (abrupt && s.Pause && job.Turn.Away is Target target)
                Task.Run(() => Desktop.PauseAsync(target)).Wait(1500);
            if (!returned && (!cancelled || abrupt))
                Banner.ShowAlert(cancelled ? "Prompt cancelled" : approval ? "Approval needed" : "Prompt finished",
                    job.Turn.Origin, abrupt, s.Pause ? job.Turn.Away : null);
        }
        try { push.GetAwaiter().GetResult(); }
        catch { State.Status("Phone delivery failed. Check your connection and test again."); }
    }
}
