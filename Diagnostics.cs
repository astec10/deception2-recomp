using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using ImGuiNET;
using RecompOne.Runtime;
using RecompOne.Runtime.Config;
using RecompOne.Runtime.Diagnostics;
using RecompOne.Runtime.Events;
using RecompOne.Runtime.Hle;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Host.Window;
using Verdite.Core;

namespace Deception;

/// <summary>Kagero's opt-in measurements and local reports; no game data is exported.</summary>
public static class Diagnostics
{
    const string Prefix = "KAGEROHDMILLENNIA_";
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
    static readonly object WriteGate = new();
    static readonly List<DiagnosticSample> History = [];
    static DiagnosticSample[] _published = [];
    static string _folder = "diagnostics", _build = "?", _overlay = "(boot)";
    static string _status = "";
    static bool _installed, _warned;
    static Timer? _timer;
    static long _lastSample;
    static double _cpuAt;
    static long _underrunsAt, _stallsAt;
    static DateTimeOffset _sessionStartedUtc;

    public static void Install()
    {
        if (_installed) return;
        _installed = true;
        using (var process = Process.GetCurrentProcess())
            _sessionStartedUtc = process.StartTime.ToUniversalTime();
        Game.Configure("KAGEROHDMILLENNIA");
        _folder = Path.GetFullPath("diagnostics");
        _build = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "development";
        CrashReport.Title = $"Kagero HD Millennia {_build}";
        CrashReport.Folder = Path.GetFullPath("crashes");
        CrashReport.DumpRam = Environment.GetEnvironmentVariable(Prefix + "CRASH_RAM") == "1";
        if (double.TryParse(Game.Env("HANG"), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var hang) && double.IsFinite(hang) && hang >= 0)
            Watchdog.HangSeconds = hang;
        CrashReport.AddSection("Kagero diagnostics", SnapshotJson);

        // No King's Field stage addresses or automatic detours. Additional
        // function probes are only installed when explicitly requested.
        FrameProfiler.Configure(Game.Env("PROFILE"), Game.Env("PROFILE_OUT"),
            Game.Env("PROFILE_SPIKE"), Game.Env("PROFILE_FUNCS"), []);
        ProfilerPanel.Configure(() => Runtime.TargetFps > 0 ? 1000 / Runtime.TargetFps : 0,
            "main:8001441C", 0);
        FrameProfiler.Install();
        Profiler.FrameCompleted += OnFrame;
        Event.AddListener<OverlayLoadedEvent>(e => Volatile.Write(ref _overlay, e.Name));
        Event.AddListener<RuntimeReadyEvent>(_ =>
        {
            Localization.Merge(Strings);
            SettingsRegistry.Register(new Section());
        });
        _lastSample = Stopwatch.GetTimestamp();
        _cpuAt = CpuMilliseconds();
        _underrunsAt = Interlocked.Read(ref AudioStats.Underruns);
        _stallsAt = Interlocked.Read(ref AudioStats.Stalls);
        _timer = new Timer(_ => WriteLatest(), null, 5000, 5000);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => { _timer.Dispose(); WriteLatest(); };
    }

    public static string? ReportFatal(Exception error)
    {
        Console.Error.WriteLine($"[KageroHDMillennia] crashed: {error}");
        return CrashReport.Write("crash", error, "Kagero game entry failed");
    }

    static double CpuMilliseconds()
    {
        using var process = Process.GetCurrentProcess();
        return process.TotalProcessorTime.TotalMilliseconds;
    }

    static void OnFrame(Profiler.Frame current)
    {
        try
        {
            var now = Stopwatch.GetTimestamp();
            var elapsed = (now - _lastSample) / (double)Stopwatch.Frequency;
            if (elapsed < 1) return;
            var frames = new List<DiagnosticFrame>();
            var gpu = new List<double>();
            Span<double> passes = stackalloc double[GpuTimes.Passes];
            var cutoff = current.Start + current.Ticks - Stopwatch.Frequency;
            for (int ago = 0; ago < Math.Min(Profiler.HistoryCount, 600); ago++)
            {
                var frame = Profiler.GetFrame(ago);
                if (ago > 0 && frame.Start < cutoff) break;
                frames.Add(new(frame.Ms, frame.WorkMs, frame.WaitMs, frame.GpuMs,
                    frame.GcPauseMs, frame.JitMs, frame.AllocBytes));
                // A missing timer result is unknown, never a measured zero.
                if (GpuTimes.Supported && GpuTimes.Presents > 0 && GpuTimes.Complete >= 0
                    && GpuFrames.TryGet(frame.Index, passes)) gpu.Add(GpuFrames.Total(passes));
            }
            var cpu = CpuMilliseconds();
            var underruns = Interlocked.Read(ref AudioStats.Underruns);
            var stalls = Interlocked.Read(ref AudioStats.Stalls);
            var sample = new DiagnosticSample(DateTimeOffset.UtcNow, elapsed, Volatile.Read(ref _overlay),
                DiagnosticStatistics.Summarize(frames)!,
                Math.Clamp((cpu - _cpuAt) / (elapsed * 1000 * Environment.ProcessorCount) * 100, 0, 100),
                gpu.Count > 0 ? gpu.Average() : null, gpu.Count, GpuTimes.Supported,
                Interlocked.Read(ref GpuTimes.Dropped),
                Math.Max(0, underruns - _underrunsAt), Math.Max(0, stalls - _stallsAt),
                underruns, stalls);
            History.Add(sample);
            if (History.Count > 60) History.RemoveAt(0);
            Volatile.Write(ref _published, History.ToArray());
            _lastSample = now;
            _cpuAt = cpu;
            _underrunsAt = underruns;
            _stallsAt = stalls;
        }
        catch (Exception e) { Warn(e); } // Never let reporting remove the profiler's other listeners.
    }

    public static string SnapshotJson()
    {
        var samples = Volatile.Read(ref _published);
        JsonElement? launch = null;
        try
        {
            var path = Path.Combine(_folder, "launch-latest.json");
            if (File.Exists(path))
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                if (document.RootElement.TryGetProperty("capturedAtUtc", out var stamp)
                    && stamp.TryGetDateTimeOffset(out var captured) && captured >= _sessionStartedUtc)
                    launch = document.RootElement.Clone();
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1, product = "Kagero HD Millennia", build = _build,
            sessionStartedAtUtc = _sessionStartedUtc,
            capturedAtUtc = DateTimeOffset.UtcNow, recording = Profiler.Enabled,
            os = RuntimeInformation.OSDescription, architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            dotnet = RuntimeInformation.FrameworkDescription, logicalProcessors = Environment.ProcessorCount,
            workingSetBytes = Environment.WorkingSet, managedBytes = GC.GetTotalMemory(false),
            graphicsBackend = GpuBackendFactory.Selected.ToString(),
            graphics = new { renderScale = ConfigManager.View.RenderScale,
                trueColor = GteDepth.TrueColor, smoothTextures = GteDepth.BilinearTextures,
                smoothTexturesSupported = GteDepth.BilinearTexturesSupported, smoothMovies = GteDepth.SmoothMovies },
            audio = new { device = AudioStats.OutputDevice, mixerRunning = AudioStats.MixerRunning,
                deviceRateHz = AudioStats.DeviceRate, resampler = AudioStats.Resampler,
                underruns = Interlocked.Read(ref AudioStats.Underruns), stalls = Interlocked.Read(ref AudioStats.Stalls) },
            overlay = Volatile.Read(ref _overlay),
            latestSampleAgeMs = samples.Length == 0 ? (double?)null : (DateTimeOffset.UtcNow - samples[^1].AtUtc).TotalMilliseconds,
            samples, launch
        }, Json);
    }

    public static string? Export()
    {
        var path = Path.Combine(_folder, $"session-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
        return Write(path) ? path : null;
    }

    static void WriteLatest()
    {
        if (Volatile.Read(ref _published).Length > 0) Write(Path.Combine(_folder, "session-latest.json"));
    }

    static bool Write(string path)
    {
        try
        {
            // No lock is taken by crash-report readers. Disk writes happen on
            // the timer thread, except an explicit export or process shutdown.
            var text = SnapshotJson();
            lock (WriteGate)
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllText(path + ".tmp", text);
                File.Move(path + ".tmp", path, overwrite: true);
            }
            return true;
        }
        catch (Exception e) { Warn(e); return false; }
    }

    static void Warn(Exception e)
    {
        if (_warned) return;
        _warned = true;
        Console.Error.WriteLine($"[KageroHDMillennia] diagnostics unavailable: {e.Message}");
    }

    sealed class Section : ISettingsSection
    {
        public string Id => "kagero.diagnostics";
        public string TitleKey => "kagero.diagnostics.title";
        public int Order => 90;
        public void Draw()
        {
            var enabled = Profiler.Enabled;
            if (ImGui.Checkbox(Localization.T("kagero.diagnostics.record"), ref enabled))
            {
                FrameProfiler.Paused = !enabled;
                FrameProfiler.KeepRecording = enabled;
                FrameProfiler.UpdateEnabled();
            }
            ImGui.TextWrapped(Localization.T("kagero.diagnostics.hint"));
            var samples = Volatile.Read(ref _published);
            if (samples.Length > 0)
            {
                var last = samples[^1];
                ImGui.TextUnformatted(Localization.T("kagero.diagnostics.frame", last.Frames.Fps,
                    last.Frames.AverageMs, last.Frames.P99Ms, last.Frames.WorkMs));
                ImGui.TextUnformatted(last.GpuMs.HasValue
                    ? Localization.T("kagero.diagnostics.gpu", last.GpuMs.Value)
                    : Localization.T("kagero.diagnostics.gpu_unknown"));
            }
            ImGui.TextUnformatted(Localization.T("kagero.diagnostics.audio",
                AudioStats.Underruns, AudioStats.Stalls, AudioStats.DeviceRate));
            if (ImGui.Button(Localization.T("kagero.diagnostics.profiler")))
                ProfilerPanel.Instance.IsOpen = true;
            if (ImGui.Button(Localization.T("kagero.diagnostics.export")))
                _status = Export() is { } path ? Localization.T("kagero.diagnostics.saved", path)
                    : Localization.T("kagero.diagnostics.failed");
            if (_status.Length > 0) ImGui.TextWrapped(_status);
        }
    }

    const string Strings = """
    {"strings": {
      "kagero.diagnostics.title": {"en":"Diagnostics","pt-BR":"Diagnósticos","es-419":"Diagnósticos"},
      "kagero.diagnostics.record": {"en":"Record performance this session","pt-BR":"Registrar desempenho nesta sessão","es-419":"Registrar rendimiento en esta sesión"},
      "kagero.diagnostics.hint": {"en":"Keeps the latest 60 samples locally. Measurements describe presented frames; game logic may run at another rate. Shift+P opens the detailed profiler. Reports do not include saves or disc data.","pt-BR":"Mantém as últimas 60 amostras localmente. As medições descrevem quadros apresentados; a lógica do jogo pode ter outra frequência. Shift+P abre o perfilador detalhado. Os relatórios não incluem saves ou dados do disco.","es-419":"Guarda las últimas 60 muestras localmente. Las mediciones describen cuadros presentados; la lógica del juego puede tener otra frecuencia. Shift+P abre el perfilador detallado. Los informes no incluyen partidas ni datos del disco."},
      "kagero.diagnostics.frame": {"en":"{0:F1} presents/s | frame {1:F2} ms | p99 {2:F2} ms | work {3:F2} ms","pt-BR":"{0:F1} apresentações/s | quadro {1:F2} ms | p99 {2:F2} ms | trabalho {3:F2} ms","es-419":"{0:F1} presentaciones/s | cuadro {1:F2} ms | p99 {2:F2} ms | trabajo {3:F2} ms"},
      "kagero.diagnostics.gpu": {"en":"GPU measured passes: {0:F2} ms/frame","pt-BR":"Passes medidos da GPU: {0:F2} ms/quadro","es-419":"Pases medidos de GPU: {0:F2} ms/cuadro"},
      "kagero.diagnostics.gpu_unknown": {"en":"GPU: timer unavailable or results pending","pt-BR":"GPU: medição indisponível ou resultados pendentes","es-419":"GPU: medición no disponible o resultados pendientes"},
      "kagero.diagnostics.audio": {"en":"Audio: {0} empty queues, {1} restarts, output {2} Hz","pt-BR":"Áudio: {0} filas esvaziadas, {1} reinícios, saída {2} Hz","es-419":"Audio: {0} colas vacías, {1} reinicios, salida {2} Hz"},
      "kagero.diagnostics.profiler": {"en":"Open detailed profiler","pt-BR":"Abrir perfilador detalhado","es-419":"Abrir perfilador detallado"},
      "kagero.diagnostics.export": {"en":"Export diagnostic report","pt-BR":"Exportar relatório de diagnóstico","es-419":"Exportar informe de diagnóstico"},
      "kagero.diagnostics.saved": {"en":"Saved: {0}","pt-BR":"Salvo: {0}","es-419":"Guardado: {0}"},
      "kagero.diagnostics.failed": {"en":"Could not save the report. Check directory permissions.","pt-BR":"Não foi possível salvar o relatório. Verifique as permissões da pasta.","es-419":"No se pudo guardar el informe. Revisa los permisos de la carpeta."}
    }}
    """;
}

internal sealed record DiagnosticFrame(double Ms, double WorkMs, double WaitMs, double SwapMs, double GcMs, double JitMs, long AllocatedBytes);
internal sealed record DiagnosticStatistics(int Count, double Fps, double AverageMs, double P95Ms, double P99Ms,
    double MaxMs, double WorkMs, double WaitMs, double SwapMs, double GcMs, double JitMs, long AllocatedBytes)
{
    public static DiagnosticStatistics? Summarize(IReadOnlyList<DiagnosticFrame> frames)
    {
        if (frames.Count == 0) return null;
        var times = frames.Select(f => f.Ms).Order().ToArray();
        if (times.Any(t => !double.IsFinite(t) || t <= 0)) throw new ArgumentException("Frame durations must be finite and positive.");
        double Percentile(double q) => times[Math.Clamp((int)Math.Ceiling(times.Length * q) - 1, 0, times.Length - 1)];
        return new(frames.Count, 1000 * frames.Count / times.Sum(), times.Average(), Percentile(.95), Percentile(.99), times[^1],
            frames.Average(f => f.WorkMs), frames.Average(f => f.WaitMs), frames.Average(f => f.SwapMs),
            frames.Sum(f => f.GcMs), frames.Sum(f => f.JitMs), frames.Sum(f => f.AllocatedBytes));
    }
}
internal sealed record DiagnosticSample(DateTimeOffset AtUtc, double IntervalSeconds, string Overlay, DiagnosticStatistics Frames,
    double ProcessCpuPercent, double? GpuMs, int GpuFrames, bool GpuTimerSupported, long GpuQueriesDropped,
    long AudioUnderrunsDelta, long AudioStallsDelta, long AudioUnderrunsTotal, long AudioStallsTotal);
