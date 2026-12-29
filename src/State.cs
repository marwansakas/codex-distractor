global using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Distractor;

enum Mode { Off, Quiet, Abrupt }

record Settings
{
    public bool Enabled { get; set; } = true;
    public Mode Desktop { get; set; } = Mode.Abrupt;
    public Mode Phone { get; set; }
    public bool Approvals { get; set; } = true;
    public bool Pause { get; set; }
    public int Delay { get; set; } = 5;
    public Target? Window { get; set; }
    public string Topic { get; set; } = "";
    public static string GenerateTopic() => "cd-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
}

record Target(long Handle, int Pid, string App, string Title)
{
    public override string ToString() => App + "   /   " + Title;
}

record Turn(long Started, long Origin, bool Waiting, Target? Away = null);
record Job(string Key, string Kind, Turn Turn);

static class State
{
    internal static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexDistractor");
    static readonly JsonSerializerOptions Options = new() { Converters = { new JsonStringEnumConverter() }, WriteIndented = true };
    const string Config = "settings.json";
    public static Settings Read() => Load<Settings>(Config) ?? new();
    public static void Save(Settings settings) => Locked(() => {
        Write(Config, settings);
        if (!settings.Enabled || settings.Desktop == Mode.Off)
            foreach (var path in Directory.GetFiles(Root, "*.turn"))
            {
                if (!settings.Enabled) File.Delete(path);
                else if (Load<Turn>(Path.GetFileName(path)) is Turn t)
                    Write(Path.GetFileName(path), t with { Waiting = false, Away = null });
            }
        return true;
    });

    static T? Load<T>(string name) where T : class
    {
        var file = Path.Combine(Root, name);
        if (!File.Exists(file)) return null;
        using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        return JsonSerializer.Deserialize<T>(input, Options);
    }

    static void Write<T>(string name, T value)
    {
        Directory.CreateDirectory(Root);
        string file = Path.Combine(Root, name);
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(value, Options));
        File.Move(file + ".tmp", file, true);
    }

    static T Locked<T>(Func<T> action)
    {
        using Mutex mutex = new(false, @"Local\CodexDistractor-v1");
        try { if (!mutex.WaitOne(2000)) throw new TimeoutException(); }
        catch (AbandonedMutexException) { }
        try { return action(); } finally { mutex.ReleaseMutex(); }
    }

    public static void Status(string text)
    {
        try { Locked(() => { Write("activity.json", DateTime.Now.ToString("g") + "   " + text); return true; }); }
        catch { }
    }
    public static string Activity => Load<string>("activity.json") ?? "Waiting for the first prompt";

    // Project the hook event down to two opaque IDs and its kind. Never persist the prompt.
    public static Job? Receive(string payload, long origin) => Locked<Job?>(() => {
        using var document = JsonDocument.Parse(payload);
        string Field(string name) => document.RootElement.TryGetProperty(name, out var v) ? v.GetString() ?? "" : "";
        string kind = Field("hook_event_name"), session = Field("session_id"), turn = Field("turn_id");
        if (session.Length == 0 || turn.Length == 0) return null;
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session + "\n" + turn))) + ".turn";
        var settings = Read();
        if (!settings.Enabled || (settings.Desktop == Mode.Off && settings.Phone == Mode.Off)) return null;
        var current = Load<Turn>(key);
        if (kind == "UserPromptSubmit")
        {
            if (current != null) return null;
            Directory.CreateDirectory(Root);
            foreach (string path in Directory.EnumerateFiles(Root, "*.turn"))
                if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddDays(-7)) File.Delete(path);
            bool wait = origin != 0 && settings.Desktop != Mode.Off && settings.Window != null;
            current = new(DateTime.UtcNow.Ticks, origin, wait);
            Write(key, current);
            Status("Prompt started");
            return wait ? new(key, kind, current) : null;
        }
        if (current == null) return null;
        if (kind == "PermissionRequest")
        {
            if (!settings.Approvals) return null;
            Write(key, current with { Waiting = false, Away = null });
        }
        else if (kind == "Stop" || kind == "Interrupt") File.Delete(Path.Combine(Root, key));
        else return null;
        Status(kind switch { "Stop" => "Prompt finished", "Interrupt" => "Prompt cancelled", _ => "Approval requested" });
        return new(key, kind, current);
    });

    public static bool Pending(Job job) => Locked(() =>
        Load<Turn>(job.Key) is { Waiting: true } turn && turn.Started == job.Turn.Started);

    public static bool Switch(Job job, Func<long, Target, Target?> activate, bool allowRetry = false) => Locked(() => {
        var turn = Load<Turn>(job.Key);
        var s = Read();
        if (turn is { Waiting: true } && turn.Started == job.Turn.Started && s.Enabled && s.Desktop != Mode.Off && s.Window != null)
        {
            var away = activate(turn.Origin, s.Window);
            if (away == null && allowRetry) return false;
            Write(job.Key, turn with { Waiting = false, Away = away });
            Status(away == null ? "Skipped switch. Check the target and focus." : "Switched windows");
        }
        return true;
    });
}
