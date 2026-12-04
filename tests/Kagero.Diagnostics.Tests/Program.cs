using System.Reflection;
using System.Text.Json;
using Deception;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using RecompOne.Runtime;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Config;
using RecompOne.Runtime.Diagnostics;
using RecompOne.Runtime.Events;
using RecompOne.Runtime.Host.Window;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Memory;
using Verdite.Launcher;

var scratch = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "kagero-diagnostics-tests"));
scratch = Path.Combine(scratch, Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
Directory.SetCurrentDirectory(scratch);
Environment.SetEnvironmentVariable("KAGEROHDMILLENNIA_DATA", scratch);
Environment.SetEnvironmentVariable("KAGEROHDMILLENNIA_PROFILE", "1");
Environment.SetEnvironmentVariable("KAGEROHDMILLENNIA_CRASH_RAM", null);
Environment.SetEnvironmentVariable("KAGEROHDMILLENNIA_HANG", "NaN");
Runtime.AppId = "kagero-hd-millennia";
Runtime.CompatibilityId = "deception2";
var passed = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
void Test(string name, Action body) { body(); passed++; Console.WriteLine($"PASS: {name}"); }

Test("Percentiles, wait/swap separation and allocation totals", () =>
{
    var frames = Enumerable.Range(1, 100).Select(n => new DiagnosticFrame(n, n * .4, n * .5, n * .1, 1, 2, 1000)).ToArray();
    var result = DiagnosticStatistics.Summarize(frames)!;
    Check(result.AverageMs == 50.5 && result.P95Ms == 95 && result.P99Ms == 99 && result.MaxMs == 100, "incorrect distribution");
    Check(Math.Abs(result.Fps - 1000 / 50.5) < .001 && Math.Abs(result.WorkMs - 20.2) < .001, "incorrect rate/work");
    Check(Math.Abs(result.WaitMs + result.SwapMs + result.WorkMs - result.AverageMs) < .001, "wait charged as work");
    Check(result.GcMs == 100 && result.JitMs == 200 && result.AllocatedBytes == 100000, "incorrect totals");
    Check(DiagnosticStatistics.Summarize([]) == null, "empty measurements must be unknown");
    try { DiagnosticStatistics.Summarize([new(double.NaN, 0, 0, 0, 0, 0, 0)]); throw new Exception("accepted NaN"); }
    catch (ArgumentException) { }
});

Test("Idempotent registration, language and invalid watchdog input", () =>
{
    Diagnostics.Install();
    Diagnostics.Install();
    Event.Dispatch(new RuntimeReadyEvent());
    Check(SettingsRegistry.Sections.Count(s => s.Id == "kagero.diagnostics") == 1, "duplicate diagnostics page");
    Check(Watchdog.HangSeconds == 15, "invalid watchdog value accepted");
    Localization.SetLanguage("pt-BR");
    Check(Localization.T("kagero.diagnostics.title") == "Diagnósticos", "missing Portuguese diagnostics");
    Check(Localization.T("kagero.diagnostics.export") == "Exportar relatório de diagnóstico", "missing export label");
    Localization.SetLanguage("en");
    Check(Localization.T("kagero.diagnostics.title") == "Diagnostics", "live language change failed");
});

Test("Image quality defaults, persisted opt-out and diagnostic context", () =>
{
    GraphicsOptions.Install();
    GraphicsOptions.ApplyImageQuality();
    Check(GteDepth.TrueColor && GteDepth.BilinearTextures && GteDepth.SmoothMovies, "missing image quality defaults");
    File.WriteAllText("interface.ini", "[RecompOne]\nTrueColor=False\nSmoothTextures=False\nSmoothMovies=False\nRenderScale=4\nUnrelated=kept\n");
    ConfigManager.Load();
    GraphicsOptions.ApplyImageQuality();
    Check(!GteDepth.TrueColor && !GteDepth.BilinearTextures && !GteDepth.SmoothMovies, "saved original appearance ignored");
    Check(ConfigManager.View.GetString("Unrelated", "") == "kept" && ConfigManager.View.RenderScale == 4, "unrelated settings changed");
    Localization.SetLanguage("pt-BR");
    Check(Localization.T("kagero.graphics.smooth_textures") == "Suavizar texturas ampliadas", "missing filter translation");
    Localization.SetLanguage("en");
    using var report = JsonDocument.Parse(Diagnostics.SnapshotJson());
    var graphics = report.RootElement.GetProperty("graphics");
    Check(!graphics.GetProperty("trueColor").GetBoolean() && graphics.GetProperty("renderScale").GetInt32() == 4, "wrong graphics context");
});

Test("Real profiler event, unavailable GPU and overlay context", () =>
{
    Event.Dispatch(new OverlayLoadedEvent { Name = "open" });
    Profiler.FrameMark();
    Thread.Sleep(1100);
    Profiler.FrameMark();
    using var report = JsonDocument.Parse(Diagnostics.SnapshotJson());
    var sample = report.RootElement.GetProperty("samples").EnumerateArray().Last();
    Check(sample.GetProperty("frames").GetProperty("count").GetInt32() > 0, "no frame sample");
    Check(sample.GetProperty("gpuMs").ValueKind == JsonValueKind.Null, "missing GPU was reported as zero");
    Check(sample.GetProperty("overlay").GetString() == "open", "wrong overlay context");
});

Test("Completed GPU queries, audio deltas and bounded history", () =>
{
    var clock = typeof(Diagnostics).GetField("_lastSample", BindingFlags.NonPublic | BindingFlags.Static)!;
    void Sample()
    {
        clock.SetValue(null, System.Diagnostics.Stopwatch.GetTimestamp() - System.Diagnostics.Stopwatch.Frequency - 1);
        Profiler.FrameMark();
    }
    GpuTimes.Supported = true;
    GpuTimes.Issued = 1;
    GpuTimes.Resolve(0, GpuTimes.Pass.Scene, 5_000_000);
    GpuTimes.Presents = 1;
    GpuTimes.Complete = 0;
    Interlocked.Add(ref AudioStats.Underruns, 2);
    Interlocked.Add(ref AudioStats.Stalls, 1);
    Sample();
    using var measured = JsonDocument.Parse(Diagnostics.SnapshotJson());
    var latest = measured.RootElement.GetProperty("samples").EnumerateArray().Last();
    Check(latest.GetProperty("gpuMs").GetDouble() == 5, "GPU time diluted by frames with no issued queries");
    Check(latest.GetProperty("audioUnderrunsDelta").GetInt64() == 2 && latest.GetProperty("audioStallsDelta").GetInt64() == 1, "audio deltas lost");
    GpuTimes.Supported = false;
    for (int i = 0; i < 70; i++) Sample();
    using var bounded = JsonDocument.Parse(Diagnostics.SnapshotJson());
    Check(bounded.RootElement.GetProperty("samples").GetArrayLength() == 60, "unbounded diagnostic history");
    Check(latest.GetProperty("gpuMs").GetDouble() == 5, "previous snapshot mutated");
});

Test("Fatal entry failure persists context without a RAM dump", () =>
{
    Runtime.SetContext(new CpuContext(), new PSMemory(MemoryMap.DevkitRamSize));
    Exception failure;
    try { throw new InvalidOperationException("controlled diagnostic failure"); }
    catch (Exception e) { failure = e; }
    var path = Diagnostics.ReportFatal(failure);
    Check(path != null && File.Exists(path), "fatal report missing");
    var text = File.ReadAllText(path!);
    Check(text.Contains("Kagero HD Millennia") && text.Contains("controlled diagnostic failure"), "missing title or exception");
    Check(text.Contains("== Kagero diagnostics ==") && text.Contains("processCpuPercent"), "missing measurement context");
    Check(!Directory.EnumerateFiles("crashes", "*.ram.bin").Any(), "RAM was exported without opting in");
});

Test("Export is valid JSON and unwritable destination fails safely", () =>
{
    var path = Diagnostics.Export();
    Check(path != null && File.Exists(path), "export missing");
    using var report = JsonDocument.Parse(File.ReadAllText(path!));
    Check(report.RootElement.GetProperty("schemaVersion").GetInt32() == 1, "schema missing");
    Check(!report.RootElement.TryGetProperty("discPath", out _), "disc path leaked into export");
    File.WriteAllText("diagnostics/launch-latest.json", "{\"capturedAtUtc\":\"2000-01-01T00:00:00Z\",\"phases\":[]}");
    using var stale = JsonDocument.Parse(Diagnostics.SnapshotJson());
    Check(stale.RootElement.GetProperty("launch").ValueKind == JsonValueKind.Null, "previous session startup reused");
    var field = typeof(Diagnostics).GetField("_folder", BindingFlags.NonPublic | BindingFlags.Static)!;
    var folder = field.GetValue(null);
    var blocked = Path.Combine(scratch, "not-a-directory");
    File.WriteAllText(blocked, "occupied");
    field.SetValue(null, blocked);
    try { Check(Diagnostics.Export() == null, "failed write reported success"); }
    finally { field.SetValue(null, folder); }
});

var launcherAssembly = typeof(Launcher).Assembly;
var game = new LauncherGame { Name = "KageroHDMillennia", DisplayName = "Kagero HD Millennia",
    AppId = "kagero-hd-millennia", GameTitle = "Kagero: Deception II", Serial = "SLUS-00677",
    RecompilerConfig = "Deception.json", GameAssembly = "DiagnosticExitFixture", UpdateRepository = "astec10/deception2-recomp",
    EnableDiagnostics = true, PlayAfter = _ => null };
typeof(Launcher).GetProperty("Game")!.SetValue(null, game);
var startup = launcherAssembly.GetType("Verdite.Launcher.LaunchDiagnostics", true)!;
object? Call(string method, params object?[] values) => startup.GetMethod(method, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, values);

Test("Startup durations, failed phase and atomic latest report", () =>
{
    Call("Install");
    using ((IDisposable)Call("Measure", "compile-fixture")!) Thread.Sleep(10);
    Call("Failure", new IOException("controlled build failure"), "build");
    using var report = JsonDocument.Parse(File.ReadAllText("diagnostics/launch-latest.json"));
    var phases = report.RootElement.GetProperty("phases").EnumerateArray().ToArray();
    Check(phases.Single(p => p.GetProperty("name").GetString() == "compile-fixture").GetProperty("durationMs").GetDouble() >= 1, "missing measured duration");
    Check(phases.Any(p => p.GetProperty("name").GetString() == "build" && p.GetProperty("status").GetString() == "failed"), "failure not marked");
    Check(!File.Exists("diagnostics/launch-latest.json.tmp"), "temporary file was not replaced");
    Check(Directory.EnumerateFiles("crashes", "*.log").Count() == 2, "startup failure did not create a report");
});

Test("Launcher propagates the game entry exit code", () =>
{
    var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
        .Select(p => MetadataReference.CreateFromFile(p));
    var compilation = CSharpCompilation.Create("DiagnosticExitFixture",
        [CSharpSyntaxTree.ParseText("public static class Entry { public static int Main(string[] args) => 17; }")],
        references, new CSharpCompilationOptions(OutputKind.ConsoleApplication));
    var path = Path.Combine(scratch, "DiagnosticExitFixture.dll");
    var result = compilation.Emit(path);
    Check(result.Success, string.Join("\n", result.Diagnostics));
    var play = typeof(Launcher).GetMethod("Play", BindingFlags.NonPublic | BindingFlags.Static)!;
    Check((int)play.Invoke(null, [path, "unused-disc-fixture"])! == 17, "game failure was reported as success");
});

Console.WriteLine($"PASS: {passed} diagnostic checks; reports: {scratch}");
