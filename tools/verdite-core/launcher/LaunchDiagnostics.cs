using System.Diagnostics;
using System.Text.Json;
using RecompOne.Runtime.Diagnostics;
using Verdite.Launcher.Build;

namespace Verdite.Launcher;

/// <summary>Bounded startup timings, available even if the game never starts.</summary>
static class LaunchDiagnostics
{
    sealed record Phase(string Name, double StartedMs, double? DurationMs, string Status);
    static readonly object Gate = new();
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static readonly List<Phase> Phases = [];
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    static string _snapshot = "{}";
    static string? _path;
    static bool _warned;

    public static void Install()
    {
        if (!Launcher.Game.EnableDiagnostics || _path != null) return;
        _path = Path.Combine(Paths.Data, "diagnostics", "launch-latest.json");
        CrashReport.Title = $"{Launcher.Game.Title} {Ver.Full}";
        CrashReport.Folder = Path.Combine(Paths.Data, "crashes");
        CrashReport.DumpRam = Launcher.Game.Env("CRASH_RAM") == "1";
        CrashReport.AddSection("Launcher timings", () => Volatile.Read(ref _snapshot));
        Save();
    }

    public static IDisposable Measure(string name) => new Timing(name);
    public static void Mark(string name, string status = "completed")
    {
        if (_path == null) return;
        lock (Gate)
        {
            Phases.Add(new(name, Clock.Elapsed.TotalMilliseconds, 0, status));
            Save();
        }
    }

    public static void Failure(Exception error, string stage)
    {
        if (_path == null) return;
        Mark(stage, "failed");
        CrashReport.Write("crash", error, stage);
    }

    static void Save()
    {
        if (_path == null) return;
        if (Phases.Count > 32) Phases.RemoveRange(0, Phases.Count - 32);
        var json = JsonSerializer.Serialize(new { schemaVersion = 1, product = Launcher.Game.Title,
            build = Ver.Full, capturedAtUtc = DateTimeOffset.UtcNow, phases = Phases.ToArray() }, Json);
        Volatile.Write(ref _snapshot, json);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path + ".tmp", json);
            File.Move(_path + ".tmp", _path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!_warned) Console.Error.WriteLine($"{Launcher.Tag} startup diagnostics could not be saved: {e.Message}");
            _warned = true;
        }
    }

    sealed class Timing : IDisposable
    {
        readonly Phase? _phase;
        bool _disposed;
        public Timing(string name)
        {
            if (_path == null) return;
            lock (Gate)
            {
                _phase = new(name, Clock.Elapsed.TotalMilliseconds, null, "running");
                Phases.Add(_phase);
                Save();
            }
        }
        public void Dispose()
        {
            if (_phase == null || _disposed) return;
            _disposed = true;
            lock (Gate)
            {
                var index = Phases.IndexOf(_phase);
                if (index >= 0) Phases[index] = _phase with
                { DurationMs = Clock.Elapsed.TotalMilliseconds - _phase.StartedMs, Status = "finished" };
                Save();
            }
        }
    }
}
