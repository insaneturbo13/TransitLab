using System.Collections;
using System.Reflection;
using TransitLab.Services;
using TransitLab.ViewModels;

// This program also plays the programs TransitLab starts, so the tests need none of them installed. The run
// tests give TransitLab this program in place of Python, so it is started as EXOTIC, and again as EXOTIC's
// processes (the lines below). A copy with a plan.txt beside it is StarFix or ASTAP, and with
// TL_SOLVER_TEST_APP set it is the app that is closed while it solves: PlateSolveTests.PlayStandIn sees to
// those two before anything in this file runs.
if (args is ["-u", "-m", "exotic.exotic", _, var initsPath, ..]) { PlayExotic(initsPath); return; }
if (args is ["real-python", var launcherPid]) { PlayRealPython(int.Parse(launcherPid)); return; }
if (args is ["worker"]) { Thread.Sleep(60_000); return; }
if (args is ["-c", var code]) { if (code.Contains("__version__")) Console.Write(Environment.GetEnvironmentVariable("TL_TEST_EXOTIC_VERSION")); return; }
// ldtk's file list, as JSON
if (args is [var pickler, var namesJson, var pickle] && pickler.EndsWith(".py")) { File.Copy(namesJson, pickle, true); return; }

// A failed check ends the program with its message and exit code 1, not as a crash that Windows reports.
AppDomain.CurrentDomain.UnhandledException += (_, e) => { Console.Error.WriteLine(e.ExceptionObject); Environment.Exit(1); };

// No test touches the user's own settings and logs, nor ldtk's files: they are in a folder of this run's own,
// unless the harness has already set TRANSITLAB_DATA_DIR for the settings.
var testData = Path.Combine(Path.GetTempPath(), "tl_test_data_" + Guid.NewGuid().ToString("N"));
AppDomain.CurrentDomain.ProcessExit += (_, _) => { try { Directory.Delete(testData, true); } catch { } };
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TRANSITLAB_DATA_DIR")))
    Environment.SetEnvironmentVariable("TRANSITLAB_DATA_DIR", Path.Combine(testData, "settings"));
Environment.SetEnvironmentVariable("LDTK_ROOT", Path.Combine(testData, "ldtk"));
CannedWeb.NoNetwork();

// Waits for something that runs on the app's UI thread.
static void Finish(Task task, Action? meanwhile = null)
{
    for (var clock = System.Diagnostics.Stopwatch.StartNew(); !task.IsCompleted && clock.Elapsed.TotalSeconds < 30; Thread.Sleep(5))
    {
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        meanwhile?.Invoke();
    }
    Check(task.IsCompletedSuccessfully, $"It ends ({task.Exception?.InnerException})");
}

// Prints what EXOTIC prints on Windows; the inits file's name, or TL_TEST_EXOTIC_RUN, says which run to play.
static void PlayExotic(string inits)
{
    var utf8 = new System.Text.UTF8Encoding(false);
    var stdout = Console.OpenStandardOutput();
    void Print(string s) { stdout.Write(utf8.GetBytes(s)); stdout.Flush(); }
    string? Ask(string question) { Print(question); return new StreamReader(Console.OpenStandardInput(), utf8).ReadLine(); }
    void RunLog(string s)
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(inits)!, "QuickLook", "Diagnostics"));
        File.WriteAllText(Path.Combine(dir.FullName, "EXOTIC_RunLog_1.log"), "2026-12-23T17:08:18.795 [MainThread  ] DEBUG  log_info:9889 - [17:08] Error: Could not create the seeing plot.\r\n" + s);
    }
    const string crash = "2026-12-23T17:08:19.001 [MainThread  ] ERROR  _log_exception_with_fallback:10361 - Unhandled exception during EXOTIC run\r\n" +
                         "Traceback (most recent call last):\r\n  File \"exotic.py\", line 42600, in main\r\n    return _main_impl()\r\n           ^^^^^^^^^^^^\r\n";
    switch (Environment.GetEnvironmentVariable("TL_TEST_EXOTIC_RUN") ?? Path.GetFileNameWithoutExtension(inits))
    {
        case "steps":   // the inits file has this run's steps
            foreach (var step in File.ReadAllLines(inits))
                if (step.StartsWith("write ")) File.WriteAllText(step[6..], "");
                else if (step.StartsWith("list ")) Print($"In the folder: {string.Join(", ", Directory.GetFiles(step[5..]).Select(Path.GetFileName))}.\r\n");
                else if (step.StartsWith("exit ")) Environment.Exit(int.Parse(step[5..]));
                else Print(step + "\r\n");
            break;
        case "no-ftp":   // ldtk asks its FTP server for the list of files when there is no saved one
            if (File.Exists(Path.Combine(Environment.GetEnvironmentVariable("LDTK_ROOT")!, "server_file_list_vis-lowres.pkl"))) { Print("Limb darkening done\r\n"); break; }
            Print("Traceback (most recent call last):\r\n  File \"C:\\env\\Lib\\site-packages\\ldtk\\client.py\", line 1, in __init__\r\nTimeoutError: timed out\r\n");
            Environment.Exit(1);
            break;
        case "stop-4.3.1" or "crash-4.3.1":   // Python prints the reason; the log has none, but numba's own text with "ValueError:" in it
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(inits)!, "exotic.log"), "DEBUG:numba.core.ssa:on stmt: $230load_global.0 = global(ValueError: <class 'ValueError'>)\n" +
                                                                                         "    $102load_global.0 = global(ZeroDivisionError: <class 'ZeroDivisionError'>) ['$102load_global.0']\n");
            if (inits.Contains("crash"))
                Console.Error.Write("Traceback (most recent call last):\r\n  File \"exotic.py\", line 2172, in main\r\n    imageData = hdul[extension].data\r\n                ^^^^^^^^^^^^^^^^^^^^\r\n" +
                                    "ValueError: cannot reshape array of size 161280 into shape (500,650)\r\n" +
                                    "Exception ignored in: <function Pool.__del__ at 0x000001>\r\nTraceback (most recent call last):\r\n  File \"pool.py\", line 271, in __del__\r\nOSError: [WinError 6] The handle is invalid\r\n");
            Environment.Exit(1);
            break;
        case "talk":
            Print("Line one\r\n\x1b[33mWarning: line two\x1b[0m\r\n");
            foreach (var c in "|/-") { Print($"\rThinking {c} ... \r"); Thread.Sleep(110); }
            Print("\rThinking ... DONE!\r\n");
            Print($"Answer: {Ask("Your notes: ")}\r\n");
            break;
        case "target":
            Print("Your input pixel coordinates: [445, 232]\r\nEXOTIC's calculated pixel coordinates: [378.2266465838459, 229.79411324808873]\r\n");
            Print($"Answer: {Ask("Would you like to re-enter the pixel coordinates? (y/n): ")}\r\n");
            break;
        case "pool":   RunLog(crash + "concurrent.futures.process.BrokenProcessPool: A process ended abruptly\r\n"); Environment.Exit(1); break;
        case "memory": RunLog(crash + "MemoryError\r\n"); Environment.Exit(1); break;
        case "stop":   RunLog("2026-12-23T17:08:19.001 [MainThread  ] DEBUG  log_info:9889 - Error: every comparison star was rejected.\r\n"); break;
        case "damaged-image":
            Print("Corrupted file night1.FITS (Empty or corrupt FITS file) --removed from reduction\r\n");
            break;
        case "damaged-cache":
            Print("Traceback (most recent call last):\r\n  File \"C:\\env\\Lib\\site-packages\\ldtk\\ldtk.py\", line 1, in __init__\r\nOSError: Empty or corrupt FITS file\r\n");
            break;
        case "workers":   // like a virtual environment's python.exe: only a launcher for the real Python
            using (var python = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, $"real-python {Environment.ProcessId}") { UseShellExecute = false })!)
                python.WaitForExit();
            break;
    }
}

// Ends the moment its launcher does, and leaves its worker behind.
static void PlayRealPython(int launcherPid)
{
    using var launcher = System.Diagnostics.Process.GetProcessById(launcherPid);
    using var worker = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "worker") { UseShellExecute = false })!;
    Console.WriteLine($"worker {worker.Id}");
    launcher.WaitForExit();
    System.Diagnostics.Process.GetCurrentProcess().Kill();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

static FitsHeaderService.FitsHeader Header(params (string Key, string Value)[] cards) =>
    new(cards.ToDictionary(card => card.Key, card => card.Value));

Check(PsfService.EstimateSaturation(Header(("SATURATE", "12000"))) == 12000, "Read detector saturation from SATURATE");
Check(PsfService.EstimateSaturation(Header(("TELESCOP", " Cecilia "), ("BITPIX", "16"))) == 4096, "Recognize Cecilia's 12-bit detector");
Check(PsfService.EstimateSaturation(Header(("TELESCOP", "cecilia"), ("SATURATE", "65535"))) == 4096, "Match EXOTIC's Cecilia convention");
Check(PsfService.EstimateSaturation(Header(("TELESCOP", "Cecilia"), ("EXOBIN", "2x2"), ("SATURATE", "16384"))) == 16384, "Preserve EXOTIC's summed-pixel saturation");
Check(PsfService.EstimateSaturation(Header(("BITPIX", "16"))) == 32767, "Keep storage estimate for an unknown detector");
// Calibrated float frames carry no saturation level: infer a 16-bit camera from the pixels.
Check(PsfService.EstimateSaturation(Header(("BITPIX", "-32")), new float[] { 100f, 67073f }) == 65535, "Float frame with 16-bit data saturates at 65535");
Check(PsfService.EstimateSaturation(Header(("BITPIX", "-32")), new float[] { 100f, 250000f }) == 1e9, "Float frame beyond 16-bit range keeps the header estimate");
Check(PsfService.EstimateSaturation(Header(("BITPIX", "-32"), ("SATURATE", "50000")), new float[] { 100f, 67073f }) == 50000, "A SATURATE card still wins on a float frame");
Check(PsfService.EstimateSaturation(Header(("BITPIX", "16"), ("BZERO", "32768")), new float[] { 100f, 65504f }) == 65535, "Integer frames are unchanged");
Check(PsfService.GetGain(Header(("TELESCOP", "Cecilia"))) == 53.6, "Use EXOTIC's Cecilia gain default");
Check(PsfService.GetGain(Header(("TELESCOP", "Cecilia"), ("EGAIN", "60"))) == 60, "Preserve a valid header gain above the old arbitrary ceiling");
Check(PsfService.GetGain(Header(("GAIN", "100"))) == 1.0, "Ignore a bare GAIN that is a camera gain setting, not e-/ADU");
Check(PsfService.GetGain(Header(("GAIN", "1.5"))) == 1.5, "Accept a plausible bare GAIN in e-/ADU");
Check(PsfService.GetGain(Header(("GAIN", "139"), ("EGAIN", "0.25"))) == 0.25, "Prefer EGAIN over a gain setting");
Check(PsfService.GetGain(Header(("TELESCOP", "Cecilia"), ("GAIN", "100"))) == 53.6, "Cecilia default beats an implausible bare GAIN");
var image = new float[80, 80];
for (int y = 0; y < 80; y++)
    for (int x = 0; x < 80; x++)
        image[y, x] = (float)(10 + 3000 * Math.Exp(-((x - 40) * (x - 40) + (y - 40) * (y - 40)) / 8.0));
image[40, 40] = 4095;
Check(PsfService.Measure(image, 40, 40, 4096, 1).Saturated, "Reject clipped 4095 ADU pixels");
image[40, 40] = 3600;
Check(!PsfService.Measure(image, 40, 40, 4096, 1).Saturated, "Allow pixels below EXOTIC's existing 90% threshold");

// Exercise the actual selection method with catalogue/network work omitted.
var candidateType = typeof(GaiaCompService).GetNestedType("GaiaCandidate", BindingFlags.NonPublic)!;
var listType = typeof(List<>).MakeGenericType(candidateType);
IList NewList(params object[] values)
{
    var list = (IList)Activator.CreateInstance(listType)!;
    foreach (var value in values) list.Add(value);
    return list;
}
object Candidate(int x, int y, string source = "Gaia")
{
    var candidate = Activator.CreateInstance(candidateType, nonPublic: true)!;
    candidateType.GetProperty("XPixel")!.SetValue(candidate, x);
    candidateType.GetProperty("YPixel")!.SetValue(candidate, y);
    candidateType.GetProperty("Source")!.SetValue(candidate, source);
    return candidate;
}
var replace = typeof(GaiaCompService).GetMethod("ReplaceRejectedComparisons", BindingFlags.NonPublic | BindingFlags.Static)!;
var rejected = Candidate(100, 100, "VSP");
var survivor = Candidate(300, 300);
var gaia = Candidate(200, 200);
var vsp = Candidate(101, 101, "VSP");
var selected = NewList(rejected, survivor);
var pool = NewList(gaia, vsp, rejected);
replace.Invoke(null, [selected, pool, NewList(rejected), true]);
Check(selected.Contains(vsp) && !selected.Contains(rejected) && !pool.Contains(rejected), "Prefer VSP, remove rejects permanently, and free rejected coordinates");
replace.Invoke(null, [selected, pool, NewList(vsp), true]);
Check(selected.Contains(gaia) && !selected.Contains(vsp), "Test and replace the next failed candidate");
replace.Invoke(null, [selected, pool, NewList(gaia), true]);
Check(selected.Count == 1 && selected.Contains(survivor) && pool.Count == 0, "Exhaustion must not resurrect any reject");
var lastCandidate = Candidate(500, 500);
pool.Add(lastCandidate);
replace.Invoke(null, [selected, pool, NewList(survivor), false]);
Check(selected.Count == 1 && selected.Contains(lastCandidate), "Allow the last candidate in the replacement pool");
if (args.Length > 0)
{
    var header = FitsHeaderService.Read(args[0]);
    var pixels = PsfService.ReadFitsPixels(args[0])!;
    double saturation = PsfService.EstimateSaturation(header);
    double gain = PsfService.GetGain(header);
    Check(saturation == 4096 && gain == 53.6, "Recognize the supplied Cecilia science frame");
    Check(PsfService.Measure(pixels, 391, 345, saturation, gain).Saturated, "Reject the dataset's clipped comparison 1");
    Check(!PsfService.Measure(pixels, 431, 346, saturation, gain).Saturated, "Keep the dataset's unsaturated comparison 3");
    Console.WriteLine($"HAT-P-32 frame verified: detector saturation={saturation}, gain={gain}, saturated comp 1 rejected; unsaturated comp 3 permitted.");
}
var resultDir = Path.Combine(Path.GetTempPath(), "codex-ensemble-results-" + Guid.NewGuid());
Directory.CreateDirectory(resultDir);
File.WriteAllText(Path.Combine(resultDir, "ComparisonEnsemble.json"),
    """{"partial":true,"warning":"Partial comparison ensemble: using 2 of 3; omitted Comp 1 (overexposed in every frame)."}""");
var results = new ResultsViewModel();
results.ScanOutputFiles(resultDir);
Check(results.HasEnsembleWarning && results.EnsembleWarning.Contains("omitted Comp 1"), "Display the saved omission in Results");
results.ClearOutputImages();
Check(!results.HasEnsembleWarning, "Clear the old run's warning when starting a new run");
Console.WriteLine("Detector saturation and comparison replacement regressions passed.");


// Main-branch compatibility: exercise the actual initialization builder without
// running the desktop constructor, which starts unrelated app services.
var vmType = typeof(MainWindowViewModel);
var mainVm = (MainWindowViewModel)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(vmType);
const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
vmType.GetField("<Observation>k__BackingField", fields)!.SetValue(mainVm, new ObservationViewModel());
vmType.GetField("<EquipmentTarget>k__BackingField", fields)!.SetValue(mainVm, new EquipmentTargetViewModel());
var config = new AppConfig { UseEnsemblePhotometry = true, UseExactlyTheCompsProvided = true, AllowPartialComparisonEnsemble = true };
vmType.GetField("_cfg", fields)!.SetValue(mainVm, config);
var versionField = vmType.GetField("_detectedExoticVersion", fields)!;
var buildInits = vmType.GetMethod("BuildInits", fields)!;
foreach (var version in new string?[] { "4.3.1", null, "4.3.2.dev199+g4ec846c61.d20261104" })
{
    versionField.SetValue(mainVm, version);
    var init = (System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!;
    var optional = init["optional_info"]!.AsObject();
    bool prerelease = version?.StartsWith("4.3.2.dev") == true;
    foreach (var key in new[] { "use_ensemble_photometry_rather_than_single_comp", "use_exactly_the_comps_provided", "allow_partial_comparison_ensemble" })
        Check(optional.ContainsKey(key) == prerelease, $"Version {version ?? "unknown"}: gate {key} correctly");
    if (prerelease) Check(optional["allow_partial_comparison_ensemble"]!.GetValue<bool>(), "Send partial ensemble opt-in to updated prerelease");
    Console.WriteLine($"Main checkout initialization verified for EXOTIC {version ?? "unknown version"}: prerelease ensemble options {(prerelease ? "included" : "omitted")}.");
}
// Issue #88: new pre-release options are sent with EXOTIC's defaults, gated to the pre-release.
versionField.SetValue(mainVm, "4.3.2.dev199+g4ec846c61.d20261104");
var opt88 = ((System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!)["optional_info"]!.AsObject();
Check(opt88["ultranest_cpu_gate"]!.GetValue<bool>() && opt88["ultranest_cpu_threshold"]!.GetValue<double>() == 50, "Send CPU gate defaults");
Check(opt88["restrict_baseline_to_an_hour"]!.GetValue<bool>() && opt88["detect_bad_pixels_from_darks"]!.GetValue<bool>()
      && opt88["detect_low_pixels_before_photometry"]!.GetValue<bool>() && opt88["inflate_uncertainties_to_unit_reduced_chi2"]!.GetValue<bool>(), "Send on-by-default options");
Check(!opt88["do_heavy_final_ultranest_fit"]!.GetValue<bool>() && !opt88["force_fit_inclination"]!.GetValue<bool>(), "Send off-by-default options");
Check(!opt88.ContainsKey("use_nextastro_candidate_estimator") && !opt88.ContainsKey("bad_pixel_map"), "Ask and blank map leave keys out");
config.NextAstroCandidateEstimator = "Off";
config.BadPixelMapPath = Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid() + ".fits");
opt88 = ((System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!)["optional_info"]!.AsObject();
Check(opt88["use_nextastro_candidate_estimator"]!.GetValue<bool>() == false, "Off sends false");
Check(!opt88.ContainsKey("bad_pixel_map"), "Missing bad pixel map is not sent");
versionField.SetValue(mainVm, "4.3.1");
opt88 = ((System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!)["optional_info"]!.AsObject();
Check(!opt88.ContainsKey("ultranest_cpu_gate") && !opt88.ContainsKey("use_nextastro_candidate_estimator"), "Stable gets none of the #88 options");
config.NextAstroCandidateEstimator = "Ask";
config.BadPixelMapPath = "";
versionField.SetValue(mainVm, "4.3.2.dev199+g4ec846c61.d20261104");
Console.WriteLine("Issue #88 pre-release option checks passed.");

// Advanced settings round-trip through the view model.
var advVm = new AdvancedSettingsViewModel();
advVm.LoadFrom(new AppConfig { UltranestCpuThreshold = 70, NextAstroCandidateEstimator = "On", ForceFitInclination = true });
Check(advVm.UltranestCpuThresholdText == "70" && advVm.CandidateEstimatorIndex == 1 && advVm.ForceFitInclination, "LoadFrom maps config");
advVm.UltranestCpuThresholdText = "150";   // out of range: keep previous
advVm.MultiprocessLightcurveFitsText = "4";
var round = new AppConfig { UltranestCpuThreshold = 70 };
advVm.ApplyTo(round);
Check(round.UltranestCpuThreshold == 70 && round.MultiprocessLightcurveFits == 4 && round.NextAstroCandidateEstimator == "On" && round.ForceFitInclination, "ApplyTo maps and validates");
Console.WriteLine("Advanced settings round-trip checks passed.");

// What's New popup: a short list for the current version, every item brief.
{
    var wn = WhatsNewData.For(TransitLab.AppInfo.Version);
    Check(wn is not null && wn.Highlights.Length > 0, $"What's New has highlights for {TransitLab.AppInfo.Version}");
    foreach (var item in wn!.Highlights.Concat(wn.Other))
        Check(item.Length <= 70, $"What's New item is brief ({item.Length} chars): {item}");
    Console.WriteLine("What's New checks passed.");
}

// StarFix starting position: the frame's header first, the Target fields only as a fallback.
{
    Func<string, string> HintH(params (string K, string V)[] kv) => k => kv.FirstOrDefault(p => p.K == k).V ?? "";
    var numeric = PlateSolveService.HeaderPosition(HintH(("RA", "60.67166"), ("DEC", "-20.379497")));
    Check(numeric is { } n1 && Math.Abs(n1.Ra - 60.67166) < 1e-9 && Math.Abs(n1.Dec + 20.379497) < 1e-9 && n1.Keywords == "RA/DEC", "Header RA/DEC in degrees");
    var sexRa = PlateSolveService.HeaderPosition(HintH(("RA", "04 02 41.2"), ("DEC", "-20 22 46")));
    Check(sexRa is { } n2 && Math.Abs(n2.Ra - 60.671667) < 1e-5 && Math.Abs(n2.Dec + 20.379444) < 1e-5, $"Header RA/DEC as sexagesimal text ({sexRa})");
    var objct = PlateSolveService.HeaderPosition(HintH(("OBJCTRA", "04:02:41.2"), ("OBJCTDEC", "-20:22:46")));
    Check(objct is { } n3 && Math.Abs(n3.Ra - 60.671667) < 1e-5 && Math.Abs(n3.Dec + 20.379444) < 1e-5 && n3.Keywords == "OBJCTRA/OBJCTDEC", $"Header OBJCTRA/OBJCTDEC ({objct})");
    var negZero = PlateSolveService.HeaderPosition(HintH(("OBJCTRA", "12 00 00"), ("OBJCTDEC", "-00 30 00")));
    Check(negZero is { } n4 && Math.Abs(n4.Ra - 180) < 1e-9 && Math.Abs(n4.Dec + 0.5) < 1e-9, $"Dec of -00 30 keeps its sign ({negZero})");
    Check(PlateSolveService.HeaderPosition(HintH()) is null, "No header position when the keywords are missing");
    Check(PlateSolveService.HeaderPosition(HintH(("RA", "400"), ("DEC", "10"))) is null, "An out-of-range RA is not used");

    var dir = Path.Combine(Path.GetTempPath(), "tl_hint_" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try
    {
        string HintCard(string k, string v) => (k.PadRight(8) + "= " + v).PadRight(80);
        string WriteHintFits(string name, params string[] cards)
        {
            var hdr = string.Concat(new[] { HintCard("SIMPLE", "T"), HintCard("BITPIX", "16"), HintCard("NAXIS", "0") }.Concat(cards)) + "END".PadRight(80);
            hdr = hdr.PadRight((hdr.Length + 2879) / 2880 * 2880);
            var path = Path.Combine(dir, name);
            File.WriteAllText(path, hdr, System.Text.Encoding.ASCII);
            return path;
        }
        var wasp36 = new PlateSolveService.SolverConfig("StarFix", "") { Ra = 131.898214, Dec = -8.122781 };
        var withPos = WriteHintFits("with.fits", HintCard("RA", "60.67166"), HintCard("DEC", "-20.379497"));
        var h1 = PlateSolveService.StarFixHint(withPos, wasp36);
        Check(h1.Ra is double r1 && Math.Abs(r1 - 60.67166) < 1e-9 && h1.Text.StartsWith("header"), $"Header position wins over a stale Target ({h1.Text})");
        var noPos = WriteHintFits("without.fits");
        var h2 = PlateSolveService.StarFixHint(noPos, wasp36);
        Check(h2.Ra is double r2 && Math.Abs(r2 - 131.898214) < 1e-9 && h2.Text.StartsWith("Target"), $"Target RA/Dec used when the header has no position ({h2.Text})");
        var h3 = PlateSolveService.StarFixHint(noPos, new PlateSolveService.SolverConfig("StarFix", ""));
        Check(h3.Ra is null && h3.Text.StartsWith("none"), $"No hint at all ({h3.Text})");
    }
    finally { try { Directory.Delete(dir, true); } catch { } }
    Console.WriteLine("StarFix starting-position checks passed.");
}

config.AllowPartialComparisonEnsemble = false;
var strictInit = (System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!;
Check(!strictInit["optional_info"]!["allow_partial_comparison_ensemble"]!.GetValue<bool>(), "Preserve strict ensemble opt-out");
Console.WriteLine("Stable/pre-release compatibility checks passed.");

// ── Files written by EXOTIC 4.3.2, and TransitLab's own read back ────────────────────────────
{
    var et = mainVm.EquipmentTarget;
    var ob = mainVm.Observation;
    var inv = System.Globalization.CultureInfo.InvariantCulture;
    var applyInits = vmType.GetMethod("ApplyInits", fields)!;
    void Load(string json) => applyInits.Invoke(mainVm, [System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject()]);
    string Build() => ((System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!).ToJsonString();

    // What TransitLab writes, it can load again.
    ob.Latitude = "31.6751"; ob.Longitude = "-110.9522"; ob.Elevation = "1285";
    et.CameraType = "CCD"; et.Binning = "1x1"; et.Filter = "V"; et.PixelScale = "5.21 arcsec/pix";
    et.PlanetName = "WASP-43 b"; et.TargetRa = "154.9081869"; et.TargetDec = "-9.8064431";
    et.OrbitalPeriod = "0.813474057"; et.MidTransitTime = "2457650.409087"; et.MidTransitTimeUnc = "2.7e-05";
    et.TargetXY = "[424, 286]"; et.CompXY = "[[465, 183], [512, 263]]";
    var written = Build();
    Check(written.Contains("\"Obs. Latitude\":\"\\u002B31.6751\"") && written.Contains("\"Obs. Longitude\":\"-110.9522\""),
        "Latitude and longitude go out with a sign: EXOTIC stops and asks when one is missing");
    ob.Latitude = ob.Longitude = ob.Elevation = et.TargetRa = et.TargetDec = et.TargetXY = et.CompXY = et.MidTransitTime = "";
    Load(written);
    Check(ob.Latitude == "+31.6751" && ob.Longitude == "-110.9522", $"Reload keeps the site: \"{ob.Latitude}\", \"{ob.Longitude}\"");
    Check(et.TargetXY == "[424, 286]" && et.CompXY == "[[465, 183], [512, 263]]", $"Reload keeps the star positions: \"{et.TargetXY}\", \"{et.CompXY}\"");
    Check(Build() == written, "Loading and writing again changes nothing");

    // A longitude without a sign can be a western one that lost its minus: only the user knows, so EXOTIC gets to ask.
    Load("""{"user_info": {"Obs. Latitude": 31.68, "Obs. Longitude": "110:52:42"}}""");
    Check(ob.Latitude == "31.68" && ob.Longitude == "110.878333333", $"Loading adds no sign: \"{ob.Latitude}\", \"{ob.Longitude}\"");
    Check(Build() is var unsigned && unsigned.Contains("\"Obs. Latitude\":\"\\u002B31.68\"") && unsigned.Contains("\"Obs. Longitude\":\"110.878333333\""), "Writing adds none to a longitude");

    // EXOTIC's own sample inits.json (4.3.2, shortened): other names, sexagesimal coordinates, no filter range.
    et.Filter = "V";
    Load("""
    {"user_info": {"AAVSO Observer Code (N/A if none)": "ABC", "Secondary Observer Codes (N/A if none)": "DEF",
       "Obs. Latitude": "+32.41638889", "Obs. Longitude": "-110:44:04", "Obs. Elevation (meters)": 2616,
       "Camera Type (CCD or DSLR)": "CCD", "Pixel Binning": "1x1", "Filter Name (aavso.org/filters)": "R",
       "Target Star X & Y Pixel": [424, 286], "Comparison Star(s) X & Y Pixel": [[465, 183], [512, 263]]},
     "planetary_parameters": {"Planet Name": "HAT-P-32 b", "Host Star Name": "HAT-P-32",
       "Target Star RA": "02:04:10", "Target Star Dec": "+46:41:23", "Orbital Period (days)": 2.1500082,
       "Published Mid-Transit Time": 2455867.402743, "Published Mid-Transit Time Standard": "UNKNOWN",
       "Mid-Transit Time Uncertainty": 4.9e-05},
     "optional_info": {"Filter Minimum Wavelength (nm)": null, "Filter Maximum Wavelength (nm)": null,
       "Image Scale (Ex: 5.21 arcsecs/pixel)": "5.21 arcsecs/pixel", "stellar_variability_only": "y"}}
    """);
    Check(ob.AavsoCode == "ABC" && ob.SecondaryCode == "DEF", "Observer codes under the Colab notebooks' names");
    Check(ob.Latitude == "+32.41638889" && ob.Longitude == "-110.734444444" && ob.Elevation == "2616", $"EXOTIC's site: {ob.Latitude} {ob.Longitude} {ob.Elevation}");
    Check(et.TargetRa == "31.041666667" && et.TargetDec == "46.689722222", $"Sexagesimal RA is hours, Dec degrees: {et.TargetRa} {et.TargetDec}");
    Check(et.TargetXY == "[424, 286]" && et.CompXY == "[[465, 183], [512, 263]]", $"Star positions as JSON lists: {et.TargetXY} {et.CompXY}");
    Check(et.MidTransitTime == "2455867.402743" && et.MidTransitTimeStandard == "", $"Mid-transit time under its current name: {et.MidTransitTime} \"{et.MidTransitTimeStandard}\"");
    Check(et.FilterMin == "561.7" && et.FilterMax == "719.7", $"A file without a filter range gets the filter's own: {et.FilterMin}-{et.FilterMax}");
    Check(et.PixelScale == "5.21 arcsecs/pixel" && et.StellarVariabilityOnly, "Image scale and a y/n flag");
    et.StellarVariabilityOnly = false;

    // A file from EXOTIC's Colab notebook: NaN, N/A, folders of another computer, and the short
    // names EXOTIC also takes.
    var messages = new List<string>();
    mainVm.ShowErrorFunc = (title, text) => { messages.Add($"{title}: {text}"); return Task.CompletedTask; };
    var picked = Path.Combine(Path.GetTempPath(), $"tl-load-{Guid.NewGuid():N}.json");
    mainVm.OpenFilePickerFunc = _ => Task.FromResult<string?>(picked);
    try
    {
        File.WriteAllText(picked, """
        {"user_info": {"Directory with FITS files": "OTHER_PC", "Directory to Save Plots": "EXOTIC_output", "Directory of Darks": null,
           "AAVSO Observer Code (N/A if none)": "N/A", "Secondary Observer Codes (N/A if none)": "n/a", "Observing Notes": "N/A", "Camera Type (e.g., CCD or DSLR)": "DSLR"},
         "planetary_parameters": {"Planet Name": "WASP-43 b", "Host Star Name": "\"NaN\" star", "Orbital Period (days)": 0.813474, "Orbital Period Uncertainty": NaN,
           "Rp/Rs": 0.1594, "Rp/Rs Uncertainty": 0.0004, "a/R*": 4.867, "a/R* Uncertainty": -Infinity, "Orbital Inclination (deg)": 82.11,
           "Orbital Inclination (deg) Uncertainity": 0.1, "Orbital Eccentricity": 0.0035, "Star Metallicity [FE/H]": -0.05}}
        """.Replace("OTHER_PC", OperatingSystem.IsWindows() ? "/content/drive/MyDrive/WASP-43" : @"D:\\nights\\WASP-43"));
        mainVm.LoadInitsCommand.ExecuteAsync(null).Wait();
        Check(messages.Count == 0 && et.PlanetName == "WASP-43 b" && et.HostStarName == "\"NaN\" star" && et.OrbitalPeriod == "0.813474" && et.OrbitalPeriodUnc == "",
            $"A file with NaN loads, and the NaN is blank: {string.Join("; ", messages)} {et.PlanetName}, {et.HostStarName}, {et.OrbitalPeriodUnc}");
        Check(ob.FitsDir == "" && ob.SaveDir == "", $"Folders this computer can't have stay blank: \"{ob.FitsDir}\", \"{ob.SaveDir}\"");
        Check(ob.AavsoCode == "" && ob.SecondaryCode == "" && et.Notes == "" && et.CameraType == "DSLR", $"N/A is blank: {ob.AavsoCode}, {ob.SecondaryCode}, {et.Notes}; {et.CameraType}");
        Check(et.RpRs == "0.1594" && et.RpRsUnc == "0.0004" && et.ARs == "4.867" && et.ARsUnc == "" && et.Inclination == "82.11" && et.InclinationUnc == "0.1"
              && et.Eccentricity == "0.0035" && et.Metallicity == "-0.05",
            $"EXOTIC's other names: {et.RpRs} {et.RpRsUnc} {et.ARs} {et.ARsUnc} {et.Inclination} {et.InclinationUnc} {et.Eccentricity} {et.Metallicity}");

        foreach (var (content, why) in new[] { ("{\"user_info\": {", "a damaged file"), ("{\"rows\": []}", "some other JSON file"), ("[]", "a list") })
        {
            messages.Clear();
            File.WriteAllText(picked, content);
            mainVm.LoadInitsCommand.ExecuteAsync(null).Wait();
            Check(messages.Count == 1 && messages[0].Contains(picked) && et.PlanetName == "WASP-43 b", $"Say so for {why}, and leave the form alone: {string.Join("; ", messages)}");
        }
        messages.Clear();
        mainVm.LoadRecentSessionCommand.ExecuteAsync(new SessionRecord { Label = "x", Path = picked + ".gone" }).Wait();
        Check(messages.Count == 1, "Say so when a recent session's file is gone");
    }
    finally { File.Delete(picked); }

    // A declared time standard stays with its value, and only with that value.
    foreach (var declared in new[] { "\"Published Mid-Transit Time\": 2454963.6568, \"Published Mid-Transit Time Standard\": \"HJD_UTC\"",
                                     "\"Published Mid-Transit Time (HJD_UTC)\": 2454963.6568" })
    {
        Load("{\"planetary_parameters\": {" + declared + ", \"Published Mid-Transit Time Reference\": \"Smith 2009\"}}");
        var pp = System.Text.Json.Nodes.JsonNode.Parse(Build())!["planetary_parameters"]!;
        Check((double)pp["Published Mid-Transit Time (BJD-UTC)"]! == 2454963.6568 && (string?)pp["Published Mid-Transit Time Standard"] == "HJD_UTC"
              && (string?)pp["Published Mid-Transit Time Reference"] == "Smith 2009", "Send the time standard on: " + pp.ToJsonString());
        Check(et.MidTransitTimeLabel.Contains("HJD_UTC"), "Show the time standard next to the value");
    }
    et.MidTransitTime = "2455867.402743";
    Check(!Build().Contains("HJD_UTC") && et.MidTransitTimeLabel.Contains("BJD_TDB"), "Another value drops the old one's standard");

    // The archive's transit time keeps every digit.
    var archiveNumber = typeof(NeaService).GetMethod("F", BindingFlags.NonPublic | BindingFlags.Static)!;
    var tranmid = (string)archiveNumber.Invoke(null, [System.Text.Json.Nodes.JsonNode.Parse("2457202.184881")])!;
    Check(tranmid == "2457202.184881", "Archive mid-transit time is not rounded: " + tranmid);

    // The archive gives the transit depth in percent; it stands in for a missing or impossible Rp/Rs.
    // (Shortened rows. The archive has no TIC candidate, only ExoFOP does, and "55 Cnc e" has no transit time here.)
    string? Archive(string url)
    {
        string planet = System.Text.RegularExpressions.Regex.Match(url, @"\('([^']+)'\)|pl_name='([^']+)'").Value.Trim('(', ')').Replace("pl_name=", "").Trim('\'');
        if (url.Contains("exofop")) return """{"coordinates":{"ra":"154.9","dec":"-9.8"}}""";
        if (planet.StartsWith("TIC", StringComparison.OrdinalIgnoreCase)) return "[]";
        var values = planet switch
        {
            "55 Cnc e" => "\"pl_orbper\":0.7365,\"pl_ratror\":null,\"pl_trandep\":0.036,\"pl_trandeperr1\":0.002",
            "HATS-3 b" => "\"pl_orbper\":3.5479,\"pl_ratror\":10.1,\"pl_trandep\":1.02,\"pl_tranmid\":2456155.96734",
            _          => "\"pl_orbper\":0.8135,\"pl_ratror\":0.1594,\"pl_tranmid\":2457650.409087",
        };
        return $"[{{\"pl_name\":\"{planet}\",{values}}}]";
    }
    new CannedWeb(Archive).InPlaceOf(typeof(NeaService), typeof(ExoFopService));
    var fromDepth = NeaService.FetchAsync("55 Cnc e").Result!;
    Check(Math.Abs(double.Parse(fromDepth.RpRs, inv) - 0.018974) < 1e-6 && Math.Abs(double.Parse(fromDepth.RpRsUnc, inv) - 0.000527) < 1e-6, $"Rp/Rs from a depth of 0.036 ± 0.002%: {fromDepth.RpRs} ± {fromDepth.RpRsUnc}");
    fromDepth = NeaService.FetchAsync("HATS-3 b").Result!;
    Check(Math.Abs(double.Parse(fromDepth.RpRs, inv) - 0.10100) < 1e-5 && fromDepth.RpRsWarning.Contains("transit depth"), $"Rp/Rs 10.1 is replaced from a depth of 1.02%: {fromDepth.RpRs} ({fromDepth.RpRsWarning})");

    // A report's published transit time, not the night's own fit; and its filter range.
    var report = Path.GetTempFileName();
    string[] common = ["#TYPE=EXOPLANET", "#EXOPLANET_NAME=WASP-43 b", "#STAR_NAME=WASP-43", "#FILTER=L"];
    const string priors = "\"Period\":{\"value\":\"0.813474057\",\"uncertainty\":\"0.000000014\"},\"Rp/R*\":{\"value\":\"0.15940\",\"uncertainty\":\"0.00040\"}," +
                          "\"a/R*\":{\"value\":\"4.867\",\"uncertainty\":\"0.023\"},\"inc\":{\"value\":\"82.11\",\"uncertainty\":\"0.10\"},\"ecc\":{\"value\":\"0.0\",\"uncertainty\":null}";
    const string fitted = "#RESULTS-XC={\"Tc\":{\"value\":\"2461389.94992\",\"uncertainty\":\"0.00095\",\"units\":\"BJD_TDB\"}}";
    try
    {
        File.WriteAllLines(report, [.. common, "#PRIORS-XC={" + priors + ",\"Tc\":{\"value\":\"2457650.40909\",\"uncertainty\":\"0.000027\"}}", fitted,
            "#TIMING-XC={\"ephemeris\":{\"source_epoch\":2457650.409087,\"source_standard\":\"HJD_UTC\",\"source_reference\":\"Smith 2016\",\"model_epoch\":2457650.41,\"model_standard\":\"BJD_TDB\",\"status\":\"verified\"}}",
            "#FILTER-XC={\"name\":\"L\",\"desc\":\"Luminance\",\"filter_width\":{\"left_side_wavelength\":{\"value\":\"402.5\",\"units\":\"nm\"},\"right_side_wavelength\":{\"value\":\"698.5\",\"units\":\"nm\"}}}"]);
        var now = AavsoReportImportService.Parse(report);
        Check(now.Tc == 2457650.409087 && now.TcUnc == 0.000027 && now.TcStandard == "HJD_UTC" && now.TcReference == "Smith 2016", $"Published transit time in full, with its standard: {now.Tc} {now.TcStandard}");
        Check(now.WlMin == 402.5 && now.WlMax == 698.5, $"Filter range from filter_width: {now.WlMin}-{now.WlMax}");

        // Importing fills the form. EXOTIC 4.3.1 knows no time standards: it gets the time as the
        // report has it in BJD_TDB.
        var applyReport = vmType.GetMethod("ApplyReportAsync", fields)!;
        foreach (var (prerelease, time) in new[] { (true, ("2457650.409087", "HJD_UTC", "Smith 2016")), (false, ("2457650.41", "", "")) })
        {
            vmType.GetField("_isPrereleaseActive", fields)!.SetValue(mainVm, prerelease);
            Check(((Task<bool>)applyReport.Invoke(mainVm, [now])!).Result && (et.MidTransitTime, et.MidTransitTimeStandard, et.MidTransitTimeReference) == time,
                $"Transit time from a report, for the {(prerelease ? "pre-release" : "stable version")}: {et.MidTransitTime} \"{et.MidTransitTimeStandard}\" \"{et.MidTransitTimeReference}\"");
            Check(et.FilterMin == "402.5" && et.FilterMax == "698.5" && et.RpRs == "0.1594", $"And its filter range and radius ratio: {et.FilterMin}-{et.FilterMax}, {et.RpRs}");
        }

        File.WriteAllLines(report, [.. common, "#PRIORS-XC={" + priors + "}", fitted,
            "#FILTER-XC={\"name\":\"L\",\"desc\":\"Luminance\",\"fwhm\":[{\"value\":\"402.5\",\"units\":\"nm\"},{\"value\":\"698.5\",\"units\":\"nm\"}]}"]);
        var stable = AavsoReportImportService.Parse(report);
        Check(stable.Tc is null && stable.FittedTc == 2461389.94992 && stable.WlMin == 402.5 && stable.WlMax == 698.5, "A 4.3.1 report has no published time; its fwhm list still reads");
        Check(((Task<bool>)applyReport.Invoke(mainVm, [stable])!).Result && et.MidTransitTime == "2457650.409087", "Then the archive's is used: " + et.MidTransitTime);
        foreach (var planet in new[] { "55 Cnc e", "TIC 220432308 b" })
        {
            et.HostStarName = "WASP-43"; et.MidTransitTime = "2457650.409087"; et.Teff = "4500"; et.Logg = "4.6";
            Check(((Task<bool>)applyReport.Invoke(mainVm, [stable with { PlanetName = planet, HostStarName = planet[..^2] }])!).Result
                  && et.HostStarName == planet[..^2] && et.MidTransitTime == "2461389.94992" && et.MidTransitTimeUnc == "0.00095" && et.Teff == "" && et.Logg == "",
                $"{planet}: without one there either, the night's own time, and nothing of the previous planet's: {et.HostStarName}, {et.MidTransitTime}, {et.Teff}, {et.Logg}");
        }
    }
    finally { File.Delete(report); }

    // Values EXOTIC 4.3.2 writes as posterior intervals: History takes the ones that went to AAVSO,
    // both for a submission's own row and for a FinalParams file imported on the History tab.
    var finals = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "tl_finalparams_" + Guid.NewGuid().ToString("N"), "run")).FullName;
    try
    {
        var final432 = Path.Combine(finals, "FinalParams_WASP-43b_23-Dec-2026.json");
        File.WriteAllText(final432, "{\"FINAL PLANETARY PARAMETERS\":{" +
            "\"Mid-Transit Time (Tmid)\":\"2461389.95005 -0.00094/+0.00092 BJD_TDB\"," +
            "\"Mid-Transit Time (Tmid) best-fit with adjusted uncertainty\":\"2461389.94992 +/- 0.00095 BJD_TDB\"," +
            "\"Orbital Inclination (inc)\":\"82.1 +/- 0.3\",\"Orbital Inclination (inc) best-fit with adjusted uncertainty\":\"\"}}");
        File.WriteAllLines(Path.Combine(finals, "AAVSO_WASP-43b_23-Dec-2026.txt"), ["#TYPE=EXOPLANET", "#EXOPLANET_NAME=WASP-43 b"]);

        var history   = new HistoryViewModel();
        var submitted = new ResultsViewModel();
        submitted.ScanOutputFiles(finals);
        vmType.GetField("<History>k__BackingField", fields)!.SetValue(mainVm, history);
        vmType.GetField("<Results>k__BackingField", fields)!.SetValue(mainVm, submitted);
        vmType.GetMethod("RecordSubmissionFromFinalParams", fields)!.Invoke(mainVm, null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Check(history.Entries.Count == 1 && history.Entries[0].Tmid == "2461389.94992" && history.Entries[0].TmidUnc == "0.00095",
            "A submission's History row has Tmid with its uncertainty from a 4.3.2 pre-release");
        Check(history.Entries[0].Inc == "82.1", "A blank adjusted value leaves the plain one in use: " + history.Entries[0].Inc);

        history.OpenJsonFunc = () => Task.FromResult<string?>(final432);
        history.ImportJsonCommand.ExecuteAsync(null).Wait();
        Check(history.Entries.Count == 2 && history.Entries[0].Tmid == "2461389.94992" && history.Entries[0].TmidUnc == "0.00095" && history.Entries[0].Inc == "82.1",
            "Importing that FinalParams file gives the same Tmid, uncertainty and inclination");

        // 4.3.1 has the depth under another name, and no adjusted values.
        var run431   = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(finals)!, "run431")).FullName;
        var final431 = Path.Combine(run431, "FinalParams_HAT-P-22b_01-Jan-2026.json");
        File.WriteAllText(final431, """{"FINAL PLANETARY PARAMETERS":{"Mid-Transit Time (Tmid)":"2460676.61234 +/- 0.00067 BJD_TDB","Transit depth (Rp/Rs)^2":"2.54 +/- 0.11 [%]"}}""");
        File.SetLastWriteTimeUtc(final431, DateTime.UtcNow.AddMinutes(1));      // the newest one is the run's
        File.WriteAllLines(Path.Combine(run431, "AAVSO_HAT-P-22b_01-Jan-2026.txt"), ["#TYPE=EXOPLANET", "#EXOPLANET_NAME=HAT-P-22 b"]);
        submitted.ScanOutputFiles(run431);
        foreach (var way in new[] { "A submission", "Import JSON" })
        {
            if (way == "A submission") vmType.GetMethod("RecordSubmissionFromFinalParams", fields)!.Invoke(mainVm, null);
            else { history.OpenJsonFunc = () => Task.FromResult<string?>(final431); history.ImportJsonCommand.ExecuteAsync(null).Wait(); }
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var row = history.Entries[0];
            Check(row.Tmid == "2460676.61234" && row.TmidUnc == "0.00067" && row.Depth == "2.54" && row.RpRs == "0.025400" && row.RpRsUnc == "0.001100",
                $"{way} of 4.3.1 keeps the depth and both uncertainties: {row.Tmid} {row.TmidUnc} {row.Depth} {row.RpRs} {row.RpRsUnc}");
        }
        Check(history.Entries.Count == 4, $"Each of them is a row of its own: {history.Entries.Count}");
    }
    finally { Directory.Delete(Path.GetDirectoryName(finals)!, true); }

    // A Quick Look keeps its files, the log included, in a QuickLook subfolder.
    var qlRun = Path.Combine(Path.GetTempPath(), "tl-quicklook-" + Guid.NewGuid().ToString("N"));
    try
    {
        var qlLogs = Directory.CreateDirectory(Path.Combine(qlRun, "QuickLook", "Diagnostics")).FullName;
        File.WriteAllText(Path.Combine(qlRun, "QuickLook", "ComparisonEnsemble.json"), """{"partial":true,"warning":"Partial comparison ensemble: omitted Comp 2."}""");
        File.WriteAllText(Path.Combine(qlLogs, "EXOTIC_RunLog_20261223T162705_720316_pid1.log"), "");
        var quick = new ResultsViewModel();
        quick.ScanOutputFiles(qlRun);
        Check(quick.EnsembleWarning.Contains("omitted Comp 2"), "Quick Look shows which comparison star was left out");
        var findLog = vmType.GetMethod("FindExoticErrorLogPath", BindingFlags.NonPublic | BindingFlags.Static)!;
        Check((string?)findLog.Invoke(null, [qlRun]) is { } found && found.StartsWith(qlLogs), "Find a failed Quick Look's own log");
    }
    finally { Directory.Delete(qlRun, true); }
    Console.WriteLine("EXOTIC 4.3.2 file checks passed.");
}

// ── Running and setting up EXOTIC 4.3.2 ──────────────────────────────────────────────────────
{
    var et = mainVm.EquipmentTarget;
    var ob = mainVm.Observation;
    var work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "tl-run-" + Guid.NewGuid().ToString("N"))).FullName;
    string Dir(params string[] parts) => Directory.CreateDirectory(Path.Combine([work, .. parts])).FullName;
    void Touch(string file, DateTime? written = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, Path.GetFileName(file));
        if (written is { } t) File.SetLastWriteTime(file, t);
    }
    System.Text.Json.Nodes.JsonObject Inits(object? preReduced = null) => (System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, [preReduced])!;
    try
    {
        // The released 4.3.2 and anything later has what the 4.3.2 pre-release has.
        foreach (var (version, has) in new (string?, bool)[] { ("4.3.1", false), (null, false), ("4.3.2.dev266+g139833d6b.d20261223", true), ("4.3.2", true), ("4.4.0.dev1", true) })
        {
            versionField.SetValue(mainVm, version);
            Check(Inits()["optional_info"]!.AsObject().ContainsKey("use_ensemble_photometry_rather_than_single_comp") == has, $"Pre-release options for EXOTIC {version ?? "(unknown)"}");
        }
        versionField.SetValue(mainVm, "4.3.2.dev266+g139833d6b.d20261223");
        Check(ExoticRuntimeService.IsSameBuild("4.3.2.dev266+g139833d6b.d20261223", "4.3.2.dev266+g139833d6b.d20261224"), "The day a commit was built doesn't make it a new version");
        Check(!ExoticRuntimeService.IsSameBuild("4.3.2.dev266+g139833d6b.d20261223", "4.3.2.dev270+g0a1b2c3d4.d20261223"), "Another commit is a new version");

        // A calibration folder without FITS files isn't sent: EXOTIC would ask for another one without end.
        ob.DarksDir = Dir("night", "Darks"); ob.FlatsDir = Path.Combine(work, "gone"); ob.BiasDir = Dir("night", "Bias");
        Touch(Path.Combine(ob.DarksDir, "readme.txt")); Touch(Path.Combine(ob.BiasDir, "bias_001.FITS.gz"));
        var ui = Inits()["user_info"]!;
        Check(ui["Directory of Darks"] is null && ui["Directory of Flats"] is null && (string?)ui["Directory of Biases"] == ob.BiasDir, "Only calibration folders with FITS files are sent");
        // The pre-release also takes a single file, such as a ready-made master; .fts.gz is no name EXOTIC knows.
        var flats = Dir("night", "Flats"); var masterFlat = Path.Combine(flats, "MasterFlat.fits.fz");
        Touch(Path.Combine(flats, "flat_001.fts.gz")); ob.FlatsDir = flats;
        Check(Inits()["user_info"]!["Directory of Flats"] is null, "A folder with files EXOTIC can't take isn't sent");
        Touch(masterFlat); ob.FlatsDir = masterFlat;
        foreach (var (version, sent) in new[] { ("4.3.1", null), ("4.3.2.dev266+g139833d6b.d20261223", masterFlat) })
        {
            versionField.SetValue(mainVm, version);
            Check((string?)Inits()["user_info"]!["Directory of Flats"] == sent, $"A single master file for EXOTIC {version}: {sent ?? "no"}");
        }
        ob.DarksDir = ob.FlatsDir = ob.BiasDir = "";

        // Blank is an answer; null makes EXOTIC stop and ask.
        ob.AavsoCode = ob.SecondaryCode = et.Notes = "";
        ui = Inits()["user_info"]!;
        Check((string?)ui["AAVSO Observer Code (blank if none)"] == "" && (string?)ui["Secondary Observer Codes (blank if none)"] == "" && (string?)ui["Observing Notes"] == "",
            "Blank observer codes and notes go out as blank text");
        et.PixelScale = "0,63";
        Check((string?)Inits()["optional_info"]!["Pixel Scale (Ex: 5.21 arcsecs/pixel)"] == "0.63", "A decimal comma in the pixel scale");

        // A candidate is a planet the archive doesn't have, whatever its name; without network
        // EXOTIC's rule for names decides.
        bool IsCandidate(string planet) { et.PlanetName = planet; return et.IsCandidateAsync().Result; }
        var web = new CannedWeb(url => url.Contains("TOI-9999") ? "[]" : """[{"pl_name":"TIC 237913194 b"}]""").InPlaceOf(typeof(NeaService));
        Check(!IsCandidate("TIC 237913194 b") && web.Requests == 3 && !IsCandidate("tic 237913194 b ") && web.Requests == 3, $"A confirmed planet named TIC, asked about once: {web.Requests} requests");
        Check(IsCandidate("TOI-9999 b"), "A planet the archive doesn't have");
        new CannedWeb(_ => null).InPlaceOf(typeof(NeaService));
        foreach (var (name, candidate) in new[] { ("TOI-1019.01", true), ("TIC 220432308", true), ("WASP-12 b", false), ("TOI-214 b", false) })
            Check(IsCandidate(name) == candidate, $"Without network {name} is a candidate: {candidate}");

        // What Save & Run asks for depends on the EXOTIC that will run: this program, playing one of each.
        var self = Path.Combine(AppContext.BaseDirectory, "TransitLab.RegressionTests" + (OperatingSystem.IsWindows() ? ".exe" : ""));
        vmType.GetField("<Results>k__BackingField", fields)!.SetValue(mainVm, new ResultsViewModel());
        string message = "";
        mainVm.ShowErrorFunc = (_, text) => { message = text; return Task.CompletedTask; };
        void AskedFor(string exotic, string planet, string[] expected, string[] not)
        {
            Environment.SetEnvironmentVariable("TL_TEST_EXOTIC_VERSION", exotic);
            config.PythonExePath = self;
            et.PlanetName = planet;
            Finish((Task)vmType.GetMethod("SaveAndRunAsync", fields)!.Invoke(mainVm, ["-red"])!);   // stops here: there is no FITS folder
            Check(message.Contains("• FITS Files Directory") && expected.All(message.Contains) && !not.Any(message.Contains), $"EXOTIC {exotic}, {planet}, asked for:\n{message}");
        }
        new CannedWeb(url => url.Contains("TOI-9999") ? "[]" : """[{"pl_name":"TIC 237913194 b"}]""").InPlaceOf(typeof(NeaService));
        et.RpRs = et.ARs = et.Inclination = et.Teff = et.Logg = et.Metallicity = "";
        et.SetMidTransitTime(("2454963.6568", "HJD_UTC", ""));
        ob.Longitude = "110.88"; ob.Latitude = "31.68";
        AskedFor("4.3.2.dev266+g139833d6b", "TOI-9999 b", ["110.88 needs its sign"], ["• Rp/Rs", "• a/Rs", "• Orbital Inclination", "• Star", "• Mid-Transit Time", "• Observatory Latitude"]);
        AskedFor("4.3.2.dev266+g139833d6b", "TIC 237913194 b", ["• Rp/Rs", "• a/Rs", "• Orbital Inclination"], ["• Star", "• Mid-Transit Time"]);
        AskedFor("4.3.1", "TOI-9999 b", ["• Rp/Rs", "• a/Rs", "• Orbital Inclination", "• Star Effective", "• Star Metallicity", "• Star Surface", "• Mid-Transit Time  (it is in HJD_UTC"], []);
        et.SetMidTransitTime(("2454963.6568", "bjd-tdb", "")); ob.Longitude = "-110.88";
        AskedFor("4.3.1", "TOI-9999 b", ["• Rp/Rs"], ["• Mid-Transit Time", "• Observatory Longitude"]);
        versionField.SetValue(mainVm, "4.3.2.dev266+g139833d6b.d20261223");

        // A re-fit of a report keeps the report's own site.
        var report = Path.Combine(work, "AAVSO_x.txt");
        File.WriteAllLines(report, ["#TYPE=EXOPLANET", "#EXOPLANET_NAME=WASP-43 b", "#OBSLAT=+31.68", "#OBSLON=-110.88", "#OBSELEV=1268.0",
            "#PRIORS-XC={\"Period\":{\"value\":\"0.813\"},\"Rp/R*\":{\"value\":\"0.159\"},\"a/R*\":{\"value\":\"4.867\"},\"inc\":{\"value\":\"82.11\"},\"ecc\":{\"value\":\"0.0\"}}",
            "#RESULTS-XC={\"Tc\":{\"value\":\"2461389.94992\"}}"]);
        var data = AavsoReportImportService.Parse(report);
        ob.Latitude = "-33.85"; ob.Longitude = "151.2"; ob.Elevation = "10";
        ui = Inits(new MainWindowViewModel.PreReducedExtras(report, "BJD_TDB", "flux", 60, null, null, null, null, data.Latitude, data.Longitude, data.Elevation))["user_info"]!;
        Check((string?)ui["Obs. Latitude"] == "+31.68" && (string?)ui["Obs. Longitude"] == "-110.88" && (double)ui["Obs. Elevation (meters; Note: leave blank if unknown)"]! == 1268,
            "The report's site, not the one in the form: " + ui.ToJsonString());
        Check((string?)Inits()["user_info"]!["Obs. Latitude"] == "-33.85", "The form's site for everything else");

        // After a restart the save folder holds every run: the report and its picture come from one run.
        var (run1, run2) = (Dir("save", "WASP-43 b_Results1"), Dir("save", "HAT-P-32 b_Results1"));
        var early = DateTime.Now.AddHours(-2);
        Touch(Path.Combine(run1, "inits_1.json")); Touch(Path.Combine(run2, "inits_2.json"));
        Touch(Path.Combine(run1, "AAVSO_Files", "AAVSO_WASP-43b.txt"), early); Touch(Path.Combine(run1, "FinalLightCurve_WASP-43b.png"), early);
        Touch(Path.Combine(run2, "QuickLook", "FinalLightCurve_HAT-P-32b.png"));
        Check(ResultsViewModel.LatestReportRun(Path.Combine(work, "save")) == run1, "The newest report's run");
        var view = new ResultsViewModel();
        view.ScanOutputFiles(ResultsViewModel.LatestReportRun(Path.Combine(work, "save")));
        Check(view.ReportFile.Contains("WASP-43b") && view.ImageFile.Contains("WASP-43b"), $"One night's files: {view.ReportFile}, {view.ImageFile}");
        Check(ResultsViewModel.LatestReportRun(run1) == run1 && ResultsViewModel.LatestReportRun(run2) == run2, "A run folder is its own run");

        // Loading a run's settings and running again puts the new run inside the old one's folder.
        var inner = Path.Combine(run1, "WASP-43 b_Results1");
        Touch(Path.Combine(inner, "inits_3.json")); Touch(Path.Combine(inner, "QuickLook", "FinalLightCurve_WASP-43b.png"));
        Check(ResultsViewModel.TargetFiles(run1, "FinalLightCurve_*.png").SequenceEqual([Path.Combine(run1, "FinalLightCurve_WASP-43b.png")])
              && ResultsViewModel.TargetFiles(inner, "FinalLightCurve_*.png").Count == 1, "Each run shows its own picture");

        // EXOTIC tries every comparison star first and saves those fits under the final names.
        var stopped = Dir("stopped");
        Touch(Path.Combine(stopped, "Diagnostics", "comp1", "FinalLightCurve_WASP-43b.png")); Touch(Path.Combine(stopped, "Diagnostics", "comp1", "FinalParams_WASP-43b.json"));
        view = new ResultsViewModel();
        view.ScanOutputFiles(stopped);
        var realOutput = vmType.GetMethod("HasRealExoticOutput", BindingFlags.NonPublic | BindingFlags.Static)!;
        Check(!view.ImageFile.Contains("FinalLightCurve"), "A trial fit is not the result: " + view.ImageFile);
        Check(!(bool)realOutput.Invoke(null, [stopped])!, "A run with trial fits only has produced nothing");

        // A variability-only run without a catalog magnitude has only its differential plot
        // (the names a real run of EXOTIC 4.3.2 wrote).
        var sv = Dir("sv");
        Touch(Path.Combine(sv, "DifferentialMagnitude_WASP-43b_15-December-2026.png"));
        Touch(Path.Combine(sv, "Stellar_Variability_DifferentialMagnitude.png"));
        Touch(Path.Combine(sv, "working_artifacts", "Stellar_Variability_DifferentialMagnitude.png"));
        var svResults = new ResultsViewModel();
        svResults.ScanOutputFiles(sv, stellarVariabilityOnly: true);
        Check(svResults.ImageFile.Contains("Stellar_Variability_DifferentialMagnitude"), "Show the differential plot: " + svResults.ImageFile);

        // Python: the versions EXOTIC installs on, both launchers' lists, and a venv's python.exe.
        foreach (var (python, ok) in new (string?, bool)[] { ("3.11.9", false), ("3.12.10", true), ("3.14.2", true), ("3.15.0", false), (null, false) })
            Check(PythonInfo.SupportsPrerelease(python) == ok, $"EXOTIC pre-release on Python {python}: {ok}");
        foreach (var (line, version) in new[] { (@" -V:3.12 *        C:\Python312\python.exe", "3.12"), (@" -V:3.13          C:\Python313\python.exe", "3.13"),
                                                (@" -3.10-64       C:\ProgramData\anaconda3\python.exe", "3.10"), (@" -3.9-64 *      C:\Py 39\python.exe", "3.9") })
            Check(ExoticInstallService.ParsePyLauncherLine(line) is { } found && found.Version == version && found.Path.StartsWith(@"C:\") && found.Path.EndsWith("python.exe"), "Launcher line: " + line);
        Check(ExoticInstallService.ParsePyLauncherLine(@" -V:3.12-32       C:\Python312-32\python.exe") is null && ExoticInstallService.ParsePyLauncherLine("Installed Pythons found by py.exe") is null,
            "Skip 32-bit installs and headings");
        if (OperatingSystem.IsWindows())
        {
            Touch(Path.Combine(work, "venv", "Scripts", "exotic.exe")); Touch(Path.Combine(work, "venv", "Scripts", "python.exe"));
            Check(ExoticRuntimeService.DerivePythonExe(Path.Combine(work, "venv", "Scripts", "exotic.exe")) == Path.Combine(work, "venv", "Scripts", "python.exe"), "exotic.exe in a venv has python.exe beside it");
        }

        // A program that says a lot on stderr doesn't hang the setup page.
        var capture = (Task<string>)typeof(ExoticInstallService).GetMethod("RunCaptureAsync", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, OperatingSystem.IsWindows()
            ? ["cmd.exe", "/d /c \"(for /L %i in (1,1,400) do @echo a line of about forty characters, no. %i 1>&2) & echo done\"", CancellationToken.None]
            : ["/bin/sh", "-c \"i=0; while [ $i -lt 4000 ]; do echo a line of about forty characters 1>&2; i=$((i+1)); done; echo done\"", CancellationToken.None])!;
        Check(capture.Wait(TimeSpan.FromSeconds(60)) && capture.Result.Trim() == "done", "Read a program's output while it fills stderr");

        // Limb darkening: names with a dot on every PC, and only files the server has.
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new("de-DE");
            var needed = ExoticInstallService.ComputeNeededLdtkFiles(4400, 200, 4.646, 0.05, -0.05, 0.17);
            Check(needed.All(f => !f.FileName.Contains(',') && !f.ZDir.Contains(',')), "ldtk file names on a PC with a decimal comma: " + needed[0].FileName);
            var server = needed.Skip(1).GroupBy(f => f.ZDir).ToDictionary(g => g.Key, g => g.Select(f => (f.FileName, 1L)).Append(("lte99999-9.99-9.9.fits", 1L)).ToList());
            var wanted = ExoticInstallService.LdtkFilesOnServer(needed, server);
            Check(wanted.Sum(z => z.Value.Count) == needed.Count - 1 && !wanted.Any(z => z.Value.Any(f => f.Name == needed[0].FileName)), "Leave out what the PHOENIX grid doesn't have");
        }
        finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
    }
    finally { Directory.Delete(work, true); }
    Console.WriteLine("EXOTIC 4.3.2 run and setup checks passed.");
}

// ── While EXOTIC runs: its output, questions, failures, Cancel ───────────────────────────────
{
    var launch = vmType.GetMethod("LaunchExoticAsync", fields)!;
    var self = Path.Combine(AppContext.BaseDirectory, "TransitLab.RegressionTests" + (OperatingSystem.IsWindows() ? ".exe" : ""));
    var work = Path.Combine(Path.GetTempPath(), "tl-run-test-" + Guid.NewGuid().ToString("N"));
    string Dir(params string[] parts) => Directory.CreateDirectory(Path.Combine([work, .. parts])).FullName;
    var sessionLog = typeof(SessionLogService).GetField("_logPath", BindingFlags.NonPublic | BindingFlags.Static)!;
    var dialogs = new List<string>();
    vmType.GetField("<Observation>k__BackingField", fields)!.SetValue(mainVm, new ObservationViewModel());
    vmType.GetField("<EquipmentTarget>k__BackingField", fields)!.SetValue(mainVm, new EquipmentTargetViewModel { TargetXY = "[445, 232]" });
    vmType.GetField("_runStopwatch", fields)!.SetValue(mainVm, new System.Diagnostics.Stopwatch());
    mainVm.ShowErrorFunc = (title, _) => { dialogs.Add(title); return Task.CompletedTask; };

    // One run with PlayExotic (top of this file) in EXOTIC's place. Returns the Results tab's log.
    string Run(string what, Action<ResultsViewModel>? meanwhile = null, string exotic = "4.3.2.dev266", params string[] steps)
    {
        var dir = Dir(what);
        var inits = Path.Combine(dir, what + ".json");
        File.WriteAllLines(inits, steps);
        var view = new ResultsViewModel();
        vmType.GetField("<Results>k__BackingField", fields)!.SetValue(mainVm, view);
        sessionLog.SetValue(null, Path.Combine(dir, "session.log"));
        Finish((Task)launch.Invoke(mainVm, [inits, false, "-ql", new ExoticRuntime(self, null, exotic)])!, () => meanwhile?.Invoke(view));
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Check(!mainVm.IsExoticRunning && !view.IsExoticRunning && mainVm.ExoticStatusText == "", $"{what}: nothing is shown as running afterwards");
        return view.GetLogText();
    }
    void Cancel() => vmType.GetMethod("CancelExotic", fields)!.Invoke(mainVm, null);

    try
    {
        var log = Run("talk", view =>
        {
            if (!view.IsPromptActive) return;
            view.PromptInput = "Föhn wind, 12°C";
            view.SendPromptCommand.Execute(null);
        });
        Check(log.Contains("Line one\nWarning: line two\nThinking - ... \nThinking ... DONE!\nYour notes: \nAnswer: Föhn wind, 12°C\n"),
              "Show Windows line ends as single lines, the spinner in place, no colour codes, and send answers as typed:\n" + log);
        var session = File.ReadAllText(Path.Combine(work, "talk", "session.log"));
        Check(session.Contains("[EXOTIC] Line one") && session.Contains("[EXOTIC] Warning: line two") && !session.Contains("Thinking -"),
              "The session log has what EXOTIC printed, without the spinner:\n" + session);

        log = Run("target", _ => mainVm.EquipmentTarget.TargetXY = "[1, 2]");   // the user goes on to the next night
        Check(log.Contains("Answer: n\n") && log.Contains("Target X,Y [445, 232]") && log.Contains("expects your target at [378.2, 229.7]"),
              "Say it when EXOTIC finds the target elsewhere:\n" + log);

        foreach (var (what, cause) in new[] { ("pool", "concurrent.futures.process.BrokenProcessPool: A process ended abruptly"), ("memory", "MemoryError"),
                                              ("stop", "Error: every comparison star was rejected.") })
        {
            log = Run(what);
            Check(log.Contains("Likely cause: " + cause + "\n") || log.Contains("Likely cause (from EXOTIC's own run log): " + cause + "\n"),
                  $"{what}: name what stopped EXOTIC:\n" + log);
            Check(!log.Contains("expects your target"), "That was the other run's:\n" + log);
        }
        log = Run("crash-4.3.1", exotic: "4.3.1");
        Check(log.Contains("Likely cause: ValueError: cannot reshape array of size 161280 into shape (500,650)\n"), "4.3.1: name what stopped EXOTIC:\n" + log);
        log = Run("stop-4.3.1", exotic: "4.3.1");
        Check(log.Contains("exotic.log") && !log.Contains("Likely cause"), "What numba writes isn't the cause:\n" + log);

        Run("damaged-image");
        Check(dialogs.Count == 0, "A damaged image is not a limb-darkening cache problem");
        Run("damaged-cache");
        Check(dialogs.SequenceEqual(["Limb-Darkening Cache Corrupted"]), "A damaged limb-darkening file is: " + string.Join(", ", dialogs));

        int worker = 0;
        log = Run("workers", view =>
        {
            if (worker != 0 || System.Text.RegularExpressions.Regex.Match(view.GetLogText(), @"worker (\d+)") is not { Success: true } m) return;
            worker = int.Parse(m.Groups[1].Value);
            Cancel();
        });
        Check(log.Contains("EXOTIC run cancelled.") && !log.Contains("exited with code"), "Cancel is reported as cancelled:\n" + log);
        bool Alive()
        {
            try { using var p = System.Diagnostics.Process.GetProcessById(worker); return !p.HasExited; }
            // gone; or Windows has given its number to a program that this one may not look at
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
        }
        for (int i = 0; i < 50 && Alive(); i++) Thread.Sleep(100);
        Check(!Alive(), "Cancel ends EXOTIC's worker processes too");

        // Neither ldtk's FTP server nor the first mirror answers. TransitLab gets the models from the second one and
        // starts EXOTIC again, all as one run; Cancel ends it at any point, and leaves no half of a file for ldtk.
        var ldtk = Environment.GetEnvironmentVariable("LDTK_ROOT")!; var savedList = Path.Combine(ldtk, "server_file_list_vis-lowres.pkl");
        void NoLdtkFiles() { if (Directory.Exists(ldtk)) Directory.Delete(ldtk, true); }
        string[] Models() => Directory.Exists(ldtk) ? Directory.GetFiles(Path.Combine(ldtk, "cache_vis-lowres"), "*", SearchOption.AllDirectories) : [];
        bool WholeList() => System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string[]>>(File.ReadAllText(savedList))!.Sum(z => z.Value.Length) == 7260;
        mainVm.EquipmentTarget.Teff = "4400"; mainVm.EquipmentTarget.Logg = "4.646"; mainVm.EquipmentTarget.Metallicity = "-0.05";
        NoLdtkFiles();
        bool running = true; int toFirst = 0;
        CannedWeb Mirrors() => new CannedWeb(url => { running &= mainVm.IsExoticRunning; if (url.Contains("nextastro")) return "a model"; toFirst++; return null; }).InPlaceOf(typeof(ExoticInstallService));
        Mirrors();
        log = Run("no-ftp");
        Check(log.Contains("Limb darkening done\n") && !log.Contains("incomplete") && Models().Length > 0 && Models().All(f => f.EndsWith(".fits") && File.ReadAllText(f) == "a model") && WholeList(), $"The second mirror's {Models().Length} models and the whole list:\n{log}");
        Check(running && toFirst < 10, $"It is one run ({running}), and doesn't try the first mirror for each file ({toFirst} times)");
        NoLdtkFiles();
        Mirrors().Halfway = Cancel;
        log = Run("no-ftp");
        Check(log.Contains("EXOTIC run cancelled.") && !log.Contains("Retrying") && Models().Length == 0, $"Cancelled while it gets the models, with {Models().Length} left:\n{log}");

        // A run that got past a network problem by itself needs no second one.
        log = Run("steps", steps: ["  File \"C:\\env\\Lib\\site-packages\\ldtk\\client.py\", line 1, in __init__", "TimeoutError: timed out", "Now from a mirror"]);
        Check(log.Contains("Now from a mirror") && !log.Contains("Fetching"), "It succeeded:\n" + log);

        // TransitLab 2 saved lists with one star's files. The next run gets the whole list, and
        // later ones leave it alone.
        NoLdtkFiles(); Directory.CreateDirectory(ldtk); File.WriteAllText(savedList, "{}");
        log = Run("steps");
        Check(log.Contains("list of limb-darkening files is incomplete") && WholeList(), "Complete a short list:\n" + log);
        Check(!Run("steps").Contains("incomplete"), "The whole list is whole");
        File.WriteAllText(Path.Combine(ldtk, "notes.txt"), "");
        Finish(ExoticInstallService.ClearLdtkCacheAsync());
        Run("steps");
        Check(Directory.GetFileSystemEntries(ldtk).Select(Path.GetFileName).SequenceEqual(["notes.txt"]), "Clearing the cache takes ldtk's files only, and without a list ldtk makes its own");
        NoLdtkFiles();

        // Field Scan calibrates with one run's masters: the last run's that succeeded and had some.
        var lights = Dir("lights"); var masters = Path.Combine(lights, "_exotic_masters");
        mainVm.Observation.FitsDir = lights;
        string Writes(string master) => "write " + Path.Combine(lights, master);
        string Kept() => string.Join(" ", Directory.GetFiles(masters).Select(Path.GetFileName).Order());
        File.WriteAllText(Path.Combine(lights, "light_1.fits"), ""); File.WriteAllText(Path.Combine(lights, "MasterBias.fits"), "");
        log = Run("steps", steps: ["list " + lights, "exit 1"]);
        Check(log.Contains("In the folder: light_1.fits.") && Kept() == "MasterBias.fits", $"A master that lay among the lights is no light: {Kept()}\n{log}");
        var saved = Dir("save"); var ready = Path.Combine(Dir("flats"), "MasterFlat.fits"); File.WriteAllText(ready, "");
        foreach (var (what, exotic, kept, steps) in new[]
        {
            ("with darks and flats", "4.3.2.dev266", "MasterDark.fits MasterFlat.fits", new[] { Writes("MasterDark.fits"), Writes("MasterFlat.fits") }),
            ("without flats",        "4.3.2.dev266", "MasterDark.fits",                 [Writes("MasterDark.fits")]),
            ("that stopped",         "4.3.2.dev266", "MasterDark.fits",                 [Writes("MasterFlat.fits"), "exit 1"]),
            ("of 4.3.1",             "4.3.1",        "MasterDark.fits",                 []),
            ("with a ready flat",    "4.3.2.dev266", "MasterDark.fits MasterFlat.fits", [Writes("MasterDark.fits"), $"[12:00] Using existing master flat from {ready}; raw calibration frames will not be rebuilt."]),
            ("with the kept dark",   "4.3.2.dev266", "MasterDark.fits",                 [$"[12:00] Using existing master dark from {Path.Combine(masters, "MasterDark.fits")}; raw calibration frames will not be rebuilt."]),
        })
        {
            mainVm.Observation.FitsDir = lights;
            Run("steps", _ => mainVm.Observation.FitsDir = saved, exotic, steps);   // the user goes on to the next night
            Check(Kept() == kept && Directory.GetFiles(lights).Length == 1 && File.Exists(ready), $"Masters after a run {what}: {Kept()}; the lights folder: {string.Join(" ", Directory.GetFiles(lights))}");
        }

        // The save folder's are used only for lights that TransitLab never kept any for.
        var calibrate = typeof(FieldScanService).GetMethod("LoadCalibration", BindingFlags.NonPublic | BindingFlags.Static)!;
        string Calibration(string lightsDir)
        {
            object?[] call = [new FieldScanService.Options(lightsDir, saved, [], 0, 0), Header(), "light_1.fits", 4, 4, null, null];
            calibrate.Invoke(null, call);
            return $"{call[5]}{call[6]}";
        }
        foreach (var file in Directory.GetFiles(masters)) File.Delete(file);
        WriteFits(Path.Combine(saved, "MasterFlat.fits")); WriteFits(Path.Combine(masters, "MasterDark.fits.fz"));
        Check(Calibration(lights) == "EXOTIC's master dark from _exotic_masters", Calibration(lights));
        Check(Calibration(Dir("other lights")) == "EXOTIC's master flat from save", Calibration(Dir("other lights")));

        // Closing TransitLab during a run, or during the import of a report, ends EXOTIC and leaves the user's folders
        // and frames as they were. From the click on, nothing else starts EXOTIC or takes its files away.
        var asked = new List<string>(); var goOn = false;
        mainVm.ShowInfoFunc = (title, _) => { asked.Add(title); return Task.CompletedTask; };
        mainVm.ShowConfirmFunc = (title, _) => { asked.Add(title); return Task.FromResult(goOn && title == "Excluded Frames"); };
        var frames = new FrameAnalysisViewModel(); var excluded = Path.Combine(lights, "light_2.fits");
        File.WriteAllText(excluded, "");
        frames.Frames.Add(new TransitLab.Models.FrameEntry { Path = excluded, Filename = "light_2.fits", IsExcluded = true });
        foreach (var (property, value) in new (string, object)[] { ("FrameAnalysis", frames), ("MObs", new MObsViewModel()), ("Automation", new AutomationViewModel()),
                                                                   ("RecentSessions", new System.Collections.ObjectModel.ObservableCollection<SessionRecord>()) })
            vmType.GetField($"<{property}>k__BackingField", fields)!.SetValue(mainVm, value);
        var report = Path.Combine(Dir("a report"), "AAVSO_WASP-43b.txt");
        File.WriteAllLines(report, ["#TYPE=EXOPLANET", "#EXOPLANET_NAME=WASP-43 b", "#STAR_NAME=WASP-43", "#FILTER=V", "#OBSLAT=+31.68", "#OBSLON=-110.88", "#OBSELEV=1268.0",
            "#PRIORS-XC={\"Period\":{\"value\":\"0.813\"},\"Rp/R*\":{\"value\":\"0.159\"},\"a/R*\":{\"value\":\"4.867\"},\"inc\":{\"value\":\"82.11\"},\"ecc\":{\"value\":\"0.0\"}}",
            "#RESULTS-XC={\"Tc\":{\"value\":\"2461389.94992\"}}"]);
        mainVm.OpenAavsoFilePickerFunc = _ => Task.FromResult<string?>(report);
        new CannedWeb(_ => """[{"pl_name":"WASP-43 b","pl_orbper":0.8135,"pl_tranmid":2457650.409087}]""").InPlaceOf(typeof(NeaService));
        config.PythonExePath = self;
        Environment.SetEnvironmentVariable("TL_TEST_EXOTIC_VERSION", "4.3.2.dev266+g139833d6b.d20261223");
        var ob = mainVm.Observation; var et = mainVm.EquipmentTarget;
        ob.FitsDir = lights; ob.SaveDir = saved; ob.ObsDate = "23-December-2026"; ob.Latitude = "+31.68"; ob.Longitude = "-110.88";
        et.PlanetName = "WASP-43 b"; et.HostStarName = "WASP-43"; et.TargetRa = "154.9"; et.TargetDec = "-9.8"; et.OrbitalPeriod = "0.8135"; et.MidTransitTime = "2457650.409"; et.RpRs = "0.159"; et.ARs = "4.867"; et.Inclination = "82.11";
        et.CameraType = "CCD"; et.Binning = "1x1"; et.Filter = "V"; et.FilterMin = "502.8"; et.FilterMax = "586.8"; et.PixelScale = "5.2"; et.TargetXY = "[445, 232]"; et.CompXY = "[[1, 2]]";
        Environment.SetEnvironmentVariable("TL_TEST_EXOTIC_RUN", "steps");   // the inits file as it is: nothing in it is a step
        Finish(mainVm.SaveAndRunCommand.ExecuteAsync(null));
        Check(asked is ["Excluded Frames"] && ob.SaveDir == saved, $"Called off when asked about the excluded frame: {string.Join(", ", asked)}; {ob.SaveDir}");
        goOn = true;
        Finish(mainVm.SaveAndRunCommand.ExecuteAsync(null), () => { if (ob.SaveDir != saved) ob.SaveDir = lights; });
        Check(ob.SaveDir == lights, "A night loaded during the run keeps its own folder: " + ob.SaveDir);
        ob.SaveDir = saved;
        Environment.SetEnvironmentVariable("TL_TEST_EXOTIC_RUN", "workers");
        foreach (var (what, command, runs) in new (string, CommunityToolkit.Mvvm.Input.IAsyncRelayCommand, string)[]
                 { ("Save & Run", mainVm.SaveAndRunCommand, saved), ("Import AAVSO Report", mainVm.ImportAavsoReportCommand, Path.GetDirectoryName(report)!) })
        {
            var view = new ResultsViewModel();
            vmType.GetField("<Results>k__BackingField", fields)!.SetValue(mainVm, view);
            worker = 0; var during = "";
            asked.Clear(); dialogs.Clear();
            mainVm.ShowErrorFunc = (title, text) => { dialogs.Add($"{title}: {text}"); return Task.CompletedTask; };
            var run = command.ExecuteAsync(null);
            Check(!mainVm.IsExoticRunning, $"{what}: EXOTIC isn't running yet");
            Finish(mainVm.ClearLdtkCacheCommand.ExecuteAsync(null));
            Check(asked is ["EXOTIC Is Running", ..], $"{what}: the cache has to wait from the click on: {string.Join(", ", asked)}");
            Finish(run, () =>
            {
                if (worker != 0 || System.Text.RegularExpressions.Regex.Match(view.GetLogText(), @"worker (\d+)") is not { Success: true } m) return;
                worker = int.Parse(m.Groups[1].Value);
                during = $"{Path.GetDirectoryName(ob.SaveDir)}, {File.Exists(excluded)}";
                mainVm.SaveOnExit();
            });
            Check(during == $"{runs}, {what[0] == 'I'}", $"{what}: during the run its own folder, and no excluded frame: {during} {string.Join(", ", dialogs)}\n{view.GetLogText()}");
            Check(ob.SaveDir == saved && config.LastUi.SaveDir == saved && File.Exists(excluded), $"{what}: afterwards the user's: {ob.SaveDir}, saved as {config.LastUi.SaveDir}, the excluded frame: {File.Exists(excluded)}");
            for (int i = 0; i < 50 && Alive(); i++) Thread.Sleep(100);
            Check(!Alive(), $"{what}: closing ends EXOTIC");
        }
        Environment.SetEnvironmentVariable("TL_TEST_EXOTIC_RUN", null);

        mainVm.OpenAavsoFilePickerFunc = _ => { asked.Add("which report"); return Task.FromResult<string?>(null); };
        mainVm.ShowConfirmFunc = (_, _) => { asked.Add("clear"); return Task.FromResult(false); };
        foreach (var isRunning in new[] { true, false })
        {
            asked.Clear();
            vmType.GetField("isExoticRunning", fields)!.SetValue(mainVm, isRunning);
            Finish(mainVm.ImportAavsoReportCommand.ExecuteAsync(null));
            Finish(mainVm.ClearLdtkCacheCommand.ExecuteAsync(null));
            Check(asked.SequenceEqual(isRunning ? ["EXOTIC Is Running", "EXOTIC Is Running"] : ["which report", "clear"]), $"Import a report and clear the cache {(isRunning ? "during" : "without")} a run: {string.Join(", ", asked)}");
        }
    }
    finally { sessionLog.SetValue(null, ""); Directory.Delete(work, true); }
    Console.WriteLine("EXOTIC run handling checks passed.");
}

// "Debayer color-camera frames with: EXOTIC" — staging, fallback and inits (temp dirs only).
static void WriteFits(string path, params (string Key, string Value)[] extra)
{
    var cards = new List<string> { "SIMPLE  =                    T", "BITPIX  =                   16",
                                   "NAXIS   =                    2", "NAXIS1  =                    4", "NAXIS2  =                    4" };
    cards.AddRange(extra.Select(c => $"{c.Key,-8}= {c.Value,20}"));
    cards.Add("END");
    var header = string.Concat(cards.Select(c => c.PadRight(80)));
    header = header.PadRight((header.Length + 2879) / 2880 * 2880);
    var data = new byte[2880];
    for (int i = 0; i < 32; i++) data[i] = (byte)(i + 1);   // recognisable raw pixels
    File.WriteAllBytes(path, System.Text.Encoding.ASCII.GetBytes(header).Concat(data).ToArray());
}
var dbRoot = Path.Combine(Path.GetTempPath(), "tl-debayer-test-" + Guid.NewGuid().ToString("N"));
try
{
    string MakeSet(string name, string pattern, bool wcs, params string[] files)
    {
        var raw = Path.Combine(dbRoot, name); var deb = Path.Combine(raw, "Debayered");
        Directory.CreateDirectory(deb);
        foreach (var f in files)
        {
            WriteFits(Path.Combine(raw, f), ("BAYERPAT", $"'{pattern}'"));
            if (wcs) WriteFits(Path.Combine(deb, f), ("CTYPE1", "'RA---TAN'"), ("CTYPE2", "'DEC--TAN'"), ("CRVAL1", "10.5"), ("CRVAL2", "20.5"));
            else     WriteFits(Path.Combine(deb, f));
        }
        return deb;
    }
    var lightsDeb = MakeSet("Lights", "RGGB", true, "a.fits", "b.fits", "c.fits");
    WriteFits(Path.Combine(lightsDeb, "MasterDark.fits"));   // EXOTIC pre-release leaves masters here
    var darksDeb  = MakeSet("Darks", "RGGB", false, "d1.fits");
    var flatsDeb  = MakeSet("Flats", "GBRG", false, "f1.fits");

    var (plan, why) = await ExoticDebayerService.PrepareAsync(lightsDeb, darksDeb, "", "", new[] { Path.Combine(lightsDeb, "b.fits") });
    Check(plan is not null, "Plan EXOTIC debayer for matching raw lights/darks: " + why);
    Check(plan!.Pattern == "RGGB" && plan.RawDarksDir == Path.Combine(dbRoot, "Darks") && plan.RawFlatsDir is null, "Plan maps calibration folders to raw");
    var staged = Directory.GetFiles(plan.StagedLightsDir).Select(Path.GetFileName).OrderBy(n => n).ToArray();
    Check(staged.SequenceEqual(new[] { "a.fits", "c.fits" }), "Stage only non-excluded lights");
    var stagedHdr = FitsHeaderService.Read(Path.Combine(plan.StagedLightsDir, "a.fits"));
    Check(stagedHdr.Get("CTYPE1").Contains("RA---TAN") && stagedHdr.Get("BAYERPAT").Contains("RGGB"), "Staged light = raw header + WCS");
    var stagedBytes = File.ReadAllBytes(Path.Combine(plan.StagedLightsDir, "a.fits"));
    var rawBytes    = File.ReadAllBytes(Path.Combine(dbRoot, "Lights", "a.fits"));
    Check(stagedBytes.AsSpan(stagedBytes.Length - 2880).SequenceEqual(rawBytes.AsSpan(rawBytes.Length - 2880)), "Staged pixels are the raw pixels");
    Check(!FitsHeaderService.Read(Path.Combine(dbRoot, "Lights", "a.fits")).Get("CTYPE1").Contains("RA"), "Raw original untouched");

    // inits: plan present → raw dirs + demosaic, same on Stable and pre-release.
    var planField = vmType.GetField("_exoticDebayerPlan", fields)!;
    mainVm.Observation.FitsDir = lightsDeb; mainVm.Observation.DarksDir = darksDeb;
    foreach (var version in new[] { "4.3.1", "4.3.2.dev199+g4ec846c61.d20261104" })
    {
        versionField.SetValue(mainVm, version);
        planField.SetValue(mainVm, null);
        var ui0 = ((System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!)["user_info"]!.AsObject();
        Check(ui0["Demosaic Format"] is null && ui0["Demosaic Output"] is null
              && ui0["Directory with FITS files"]!.GetValue<string>() == lightsDeb
              && ui0["Directory of Darks"]!.GetValue<string>() == darksDeb, $"{version}: default (TransitLab) inits unchanged");
        planField.SetValue(mainVm, plan);
        var ui1 = ((System.Text.Json.Nodes.JsonObject)buildInits.Invoke(mainVm, new object?[] { null })!)["user_info"]!.AsObject();
        Check(ui1["Demosaic Format"]!.GetValue<string>() == "RGGB" && ui1["Demosaic Output"]!.GetValue<string>() == "green"
              && ui1["Directory with FITS files"]!.GetValue<string>() == plan.StagedLightsDir
              && ui1["Directory of Darks"]!.GetValue<string>() == plan.RawDarksDir
              && ui1["Directory of Flats"] is null, $"{version}: EXOTIC debayer inits");
    }
    planField.SetValue(mainVm, null);
    mainVm.Observation.FitsDir = ""; mainVm.Observation.DarksDir = "";
    versionField.SetValue(mainVm, "4.3.2.dev199+g4ec846c61.d20261104");

    Check(ExoticDebayerService.MapStagedPathBack(plan.StagedLightsDir) == Path.Combine(dbRoot, "Lights", "Debayered"), "Map staged path back to Debayered");
    ExoticDebayerService.Cleanup(plan);
    Check(!Directory.Exists(plan.StagedLightsDir) && File.Exists(Path.Combine(dbRoot, "Lights", "a.fits")), "Cleanup removes staging only");

    var (bad, badWhy) = await ExoticDebayerService.PrepareAsync(lightsDeb, darksDeb, flatsDeb, "", Array.Empty<string>());
    Check(bad is null && badWhy.Contains("Flats") && !Directory.Exists(Path.Combine(dbRoot, "Lights", ExoticDebayerService.StagingFolderName)), "Pattern mismatch falls back without staging");
    var (mono, monoWhy) = await ExoticDebayerService.PrepareAsync(Path.Combine(dbRoot, "Lights"), "", "", "", Array.Empty<string>());
    Check(mono is null, "Non-Debayered lights folder falls back");

    var adv = new AdvancedSettingsViewModel();
    adv.LoadFrom(new AppConfig { DebayerWith = "EXOTIC" });
    var cfgRound = new AppConfig();
    Check(adv.DebayerWithIndex == 1, "LoadFrom maps DebayerWith");
    adv.ApplyTo(cfgRound);
    Check(cfgRound.DebayerWith == "EXOTIC" && new AppConfig().DebayerWith == "TransitLab", "ApplyTo maps DebayerWith; default TransitLab");
    Console.WriteLine("Debayer-with-EXOTIC checks passed.");
}
finally
{
    try { Directory.Delete(dbRoot, true); } catch { }
}

// ── TransitLab debayering: a failure names its cause ─────────────────────────
{
    var describe = typeof(DebayerService).GetMethod("DescribeFailure", BindingFlags.NonPublic | BindingFlags.Static)!;
    string Describe(string stdout, params string[] stderr) =>
        (string)describe.Invoke(null, ["/home/u/env/bin/python3", 1, stdout, stderr.ToList()])!;
    var miss = Describe("MISSING:colour_demosaicing|No module named 'colour_demosaicing'");
    Check(miss.Contains("\"colour-demosaicing\" library") && miss.Contains("\"/home/u/env/bin/python3\" -m pip install colour-demosaicing"),
        "Missing colour_demosaicing names the pip package and command");
    Check(Describe("MISSING:colour.utilities|No module named 'colour'").Contains("pip install colour-science"), "Missing colour maps to colour-science");
    Check(Describe("MISSING:astropy.io|No module named 'astropy'").Contains("pip install astropy"), "Missing astropy");
    var crash = Describe("", "Traceback (most recent call last):", "  File \"x.py\", line 9", "PermissionError: [Errno 13] Permission denied: '/media/x/Debayered'");
    Check(crash.Contains("exited with code 1") && crash.Contains("PermissionError"), "A crash keeps Python's own error text");
    Check(Describe("").Contains("no output"), "A silent failure says so");

    // End to end: a bare Python with no libraries (a fresh venv in a temp folder).
    var venv = Path.Combine(Path.GetTempPath(), "tl_debayer_venv_" + Guid.NewGuid().ToString("N"));
    var src  = Path.Combine(Path.GetTempPath(), "tl_debayer_src_" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(src);
        var mk = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("py", ["-3.12", "-m", "venv", "--without-pip", venv]) { UseShellExecute = false })!;
        mk.WaitForExit();
        var bare = Path.Combine(venv, "Scripts", "python.exe");
        Check(File.Exists(bare), "Test venv created");
        var r = await DebayerService.DebayerDirectoryAsync(src, "", bare);
        Check(!r.Success && r.Message.Contains("missing the \"astropy\" library") && r.Message.Contains("-m pip install astropy"),
            $"Bare Python reports the missing library: {r.Message}");
        Console.WriteLine("Debayer failure-message checks passed.");
    }
    finally
    {
        try { Directory.Delete(venv, true); } catch { }
        try { Directory.Delete(src, true); } catch { }
    }
}

// ── Field Scan (#11) ──────────────────────────────────────────────────────────
{
    var fs = typeof(FieldScanService);
    var midJd = fs.GetMethod("FrameMidJd", BindingFlags.NonPublic | BindingFlags.Static)!;
    double? Jd(params (string, string)[] cards) => (double?)midJd.Invoke(null, [Header(cards), 60.0]);
    // MicroObservatory writes local time with an offset: 19:39:38.413-0700 = 02:39:38.413 UT next day.
    var mobs = Jd(("DATE-OBS", "2026-11-30T19:39:38.413-0700"))!.Value;
    var utc  = Jd(("DATE-OBS", "2026-12-01T02:39:38.413"))!.Value;
    Check(Math.Abs(mobs - utc) < 1e-8, "Field Scan reads a DATE-OBS time-zone offset");
    // JD of 2000-01-01T12:00:00 UT is 2451545.0 (+30 s mid-exposure for a 60 s frame).
    Check(Math.Abs(Jd(("DATE-OBS", "2000-01-01T12:00:00"))!.Value - (2451545.0 + 30.0 / 86400)) < 1e-8, "Field Scan JD epoch");

    var looksCal = fs.GetMethod("LooksCalibrated", BindingFlags.NonPublic | BindingFlags.Static)!;
    Check((bool)looksCal.Invoke(null, [Header(), "C:/x/TIC 1_LIGHT_V_30.00s_5243_CAL.fits"])!, "Field Scan sees a _CAL file name");
    Check((bool)looksCal.Invoke(null, [Header(("SUBDARK", "yes")), "C:/x/frame_0001.fits"])!, "Field Scan sees a SUBDARK keyword");
    Check(!(bool)looksCal.Invoke(null, [Header(("EXPTIME", "30")), "C:/x/HATP-32261201023938.FITS"])!, "Field Scan treats a raw frame as raw");

    // Point-to-point noise isn't inflated by a dip that fills a large part of the night.
    var rng = new Random(1);
    var lc = Enumerable.Range(0, 300).Select(i => (i is >= 100 and < 230 ? -0.02 : 0) + 0.004 * Math.Sqrt(-2 * Math.Log(rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble())).ToArray();
    double p2p = (double)fs.GetMethod("PointToPointSigma", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [lc])!;
    Check(p2p is > 0.0035 and < 0.0047, $"Field Scan point-to-point noise ignores a long dip (got {p2p:F4})");
    // Flat-topped (clipped) star cores are caught on float frames with no saturation level.
    var apMeth = fs.GetMethod("Aperture", BindingFlags.NonPublic | BindingFlags.Static)!;
    bool FlatTop(double clip)
    {
        const int n = 81; var img = new float[n, n]; var raw = new float[n * n];
        double sg = 8.0 / 2.3548;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            double v = 100 + 60000 * Math.Exp(-((x - 40) * (x - 40) + (y - 40) * (y - 40)) / (2 * sg * sg)) + 10 * Math.Sin(x * 7.1 + y * 3.3);
            v = Math.Min(v, clip); img[y, x] = (float)v; raw[y * n + x] = (float)v;
        }
        var r = apMeth.Invoke(null, [img, raw, n, 40.0, 40.0, 20.0, 24.0, 30.0, 1.0, new float[4000], 8.0, true])!;
        return (bool)r.GetType().GetField("Item4")!.GetValue(r)!;
    }
    Check(!FlatTop(1e9), "Field Scan leaves an unclipped star alone");
    Check(FlatTop(30000), "Field Scan sees a clipped (flat-topped) star");

    // Light centre: a lone star stays put; when a neighbour inside the window dims, the centre
    // moves away from it.
    (double Dx, double Dy) Centre(double nbFlux)
    {
        const int n = 81; var img = new float[n, n]; var raw = new float[n * n];
        double sg = 4.0 / 2.3548;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            double v = 100 + 20000 * Math.Exp(-((x - 40) * (x - 40) + (y - 40) * (y - 40)) / (2 * sg * sg))
                           + nbFlux * Math.Exp(-((x - 44) * (x - 44) + (y - 40) * (y - 40)) / (2 * sg * sg));
            img[y, x] = (float)v; raw[y * n + x] = (float)v;
        }
        var r = apMeth.Invoke(null, [img, raw, n, 40.0, 40.0, 10.0, 14.0, 20.0, 1.0, new float[4000], 4.0, false])!;
        return ((double)r.GetType().GetField("Item5")!.GetValue(r)!, (double)r.GetType().GetField("Item6")!.GetValue(r)!);
    }
    var lone = Centre(0);
    Check(Math.Abs(lone.Dx) < 0.01 && Math.Abs(lone.Dy) < 0.01, $"Field Scan light centre of a lone star ({lone.Dx:F3}, {lone.Dy:F3})");
    var full = Centre(6000); var dimmed = Centre(3000);
    Check(dimmed.Dx < full.Dx - 0.05, $"Field Scan light centre moves away from a dimming neighbour ({full.Dx:F3} → {dimmed.Dx:F3})");

    // Significance against other stars' shifts in the same window
    var core = fs.GetMethod("CentroidShiftCore", BindingFlags.NonPublic | BindingFlags.Static)!;
    var shiftPool = Enumerable.Range(0, 30).Select(i => (Math.Sin(i * 1.7) * 0.02, Math.Cos(i * 2.3) * 0.02)).ToList();
    double Sig((double, double) real) { var r = core.Invoke(null, [real, shiftPool])!; return (double)r.GetType().GetField("Item3")!.GetValue(r)!; }
    Check(Sig((0.2, 0.0)) > 4, "Field Scan flags a shift far outside the field's spread");
    Check(Sig((0.01, -0.01)) < 2, "Field Scan ignores a shift like the field's");
    Check(core.Invoke(null, [(0.2, 0.0), shiftPool.Take(5).ToList()]) is null, "Field Scan needs at least 10 comparison stars for the shift test");

    // ZTF: only clean points (catflags 0), each object/band on its own median
    var ztf = ZtfLightCurveService.Parse("oid,expid,hjd,mjd,mag,magerr,catflags,filtercode,ra,dec\n" +
        string.Join("\n", Enumerable.Range(0, 12).Select(i => $"1,{i},0,{59000 + i},{(i == 5 ? 15.5 : 15.0 + 0.01 * Math.Sin(i * 1.3)).ToString(System.Globalization.CultureInfo.InvariantCulture)},0.01,{(i == 7 ? 32768 : 0)},zr,1,1")) + "\n");
    Check(ztf.Count == 11, $"ZTF keeps only clean points ({ztf.Count})");
    var (zp, zst) = ZtfLightCurveService.Relative(ztf);
    Check(zst["r"].Faint5 == 1 && Math.Abs(zp.First(p => p.Mjd == 59005).DMag - 0.5) < 0.02, "ZTF faint point counted, relative to the median");
    Console.WriteLine("Field Scan checks passed.");
}

// Issue #97: tile-compressed FITS (.fz). Each fixture was compressed by astropy (CFITSIO) and its
// .f32 is astropy's own decode (tests/fixtures/fz/make_fz_fixtures.py). Every pixel must match.
{
    var fzDir = Path.Combine(AppContext.BaseDirectory, "fixtures", "fz");
    var expectedFiles = Directory.GetFiles(fzDir, "*.f32");
    Check(expectedFiles.Length >= 14, $"Found the .fz fixtures ({expectedFiles.Length})");
    foreach (var f32 in expectedFiles)
    {
        var fz = Path.ChangeExtension(f32, ".fits.fz");
        var raw = File.ReadAllBytes(f32);
        var expected = new float[raw.Length / 4];
        Buffer.BlockCopy(raw, 0, expected, 0, raw.Length);

        Check(FitsCompressionService.IsCompressed(fz), $"{Path.GetFileName(fz)} is recognized as compressed");
        var img = FitsImageService.Load(fz);
        Check(img.Width == 64 && img.Height == 40, $"{Path.GetFileName(fz)} size {img.Width}x{img.Height}");
        int bad = 0;
        for (int i = 0; i < expected.Length; i++)
        {
            float e = expected[i], a = img.Pixels[i];
            bool same = float.IsNaN(e) ? float.IsNaN(a) : a == e;
            if (!same && bad++ < 3) Console.WriteLine($"  {Path.GetFileName(fz)} pixel {i}: TransitLab {a}, astropy {e}");
        }
        Check(bad == 0, $"{Path.GetFileName(fz)} decodes pixel-identical to astropy ({bad} differ)");
    }

    foreach (var (name, says) in new[] { ("u16_hcompress", "HCOMPRESS compression is not supported"),
                                         ("u16_plio",      "PLIO compression is not supported") })
    {
        var fz = Path.Combine(fzDir, name + ".fits.fz");
        string msg = "";
        try { FitsImageService.Load(fz); } catch (NotSupportedException ex) { msg = ex.Message; }
        Check(msg.Contains(says) && msg.Contains("RICE_1 (NASA-preferred"), $"{name} is refused in plain words: \"{msg}\"");
        Check(PsfService.ReadFitsPixels(fz) is null, $"{name} gives no pixels to photometry");
    }
    Check(FitsCompressionService.CompressionType(Path.Combine(fzDir, "u16_gzip2.fits.fz")) == "GZIP_2", "Read ZCMPTYPE");

    // Plate solving a .fz: the uncompressed copy given to ASTAP / Astrometry.net / NextAstro has
    // exactly the decoded pixels and the image's header cards; the WCS goes into the .fz image header.
    var tmpDir = Path.Combine(Path.GetTempPath(), $"TransitLab_fztest_{Guid.NewGuid():N}");
    Directory.CreateDirectory(tmpDir);
    try
    {
        foreach (var f32 in expectedFiles)
        {
            var fz = Path.ChangeExtension(f32, ".fits.fz");
            var copy = Path.Combine(tmpDir, Path.GetFileNameWithoutExtension(f32) + ".fits");
            FitsCompressionService.WriteUncompressedCopy(fz, copy);
            Check(!FitsCompressionService.IsCompressed(copy), $"{Path.GetFileName(copy)} is uncompressed");
            var a = FitsImageService.Load(fz).Pixels; var b = FitsImageService.Load(copy).Pixels;
            Check(a.Length == b.Length && a.Zip(b).All(p => p.First == p.Second || (float.IsNaN(p.First) && float.IsNaN(p.Second))),
                  $"{Path.GetFileName(copy)} holds exactly the decoded pixels");
            Check(FitsHeaderService.Read(copy).Get("OBJECT") == "fixture", $"{Path.GetFileName(copy)} keeps the image's header cards");
        }

        var target = Path.Combine(tmpDir, "solved.fits.fz");
        File.Copy(Path.Combine(fzDir, "u16_gzip2.fits.fz"), target);
        var before = FitsImageService.Load(target).Pixels;
        string C(string kw, string v) => $"{kw,-8}= {v,20}".PadRight(80);
        var wcsHeader = System.Text.Encoding.ASCII.GetBytes(string.Concat(
            C("SIMPLE", "T"), C("CTYPE1", "'RA---TAN'"), C("CTYPE2", "'DEC--TAN'"), C("CRVAL1", "61.5"), C("CRVAL2", "20.25"),
            C("CRPIX1", "32.5"), C("CRPIX2", "20.5"), C("CD1_1", "-7.2E-05"), C("CD1_2", "0.0"), C("CD2_1", "0.0"), C("CD2_2", "7.2E-05"),
            "END".PadRight(80)).PadRight(2880));
        object? Private(string method, params object?[] args) => typeof(PlateSolveService).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, args);
        Private("WriteWcsToFits", target, wcsHeader, Private("FileVersion", target));
        var hdr = FitsHeaderService.Read(target);
        Check(hdr.Get("CTYPE1") == "RA---TAN" && hdr.GetDouble("CRVAL1") == 61.5 && hdr.Get("OBJECT") == "fixture",
              "WCS written into the .fz image header (where TransitLab and EXOTIC read it)");
        Check(FitsImageService.Load(target).Pixels.SequenceEqual(before), "Writing the WCS leaves a .fz frame's pixels unchanged");
        var primaryHasWcs = System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(target), 0, 2880).Contains("CTYPE1");
        Check(!primaryHasWcs, "The .fz empty primary header gets no WCS");
    }
    finally { try { Directory.Delete(tmpDir, true); } catch { } }
    Check(FitsCompressionService.Describe("RICE_1").StartsWith("RICE_1 (NASA-preferred: HEASARC's recommended standard"), "RICE_1 carries the NASA-preferred label");
    Console.WriteLine($".fz decoding checks passed ({expectedFiles.Length} types identical to astropy; HCOMPRESS/PLIO refused).");
}

// Issue #101: SIP distortion. Expected values are astropy's (tests/fixtures/wcs/make_wcs_fixtures.py):
// pixel -> sky and sky -> pixel must agree to 0.01 px over the whole frame, corners included.
{
    var wcsDir = Path.Combine(AppContext.BaseDirectory, "fixtures", "wcs");
    FitsHeaderService.FitsHeader ReadHdr(string path)
    {
        var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var card in File.ReadAllLines(path))
        {
            if (card.Length < 10 || card[8] != '=') continue;
            var val = card[9..].Split('/')[0].Trim();
            if (val.StartsWith('\'')) val = val.Trim('\'').Trim();
            kv[card[..8].TrimEnd()] = val;
        }
        return new FitsHeaderService.FitsHeader(kv);
    }
    var inv = System.Globalization.CultureInfo.InvariantCulture;
    static double SepDeg(double r1, double d1, double r2, double d2)
    {
        double r = Math.PI / 180, a = Math.Sin((d2 - d1) * r / 2), b = Math.Sin((r2 - r1) * r / 2);
        return 2 * Math.Asin(Math.Min(1, Math.Sqrt(a * a + Math.Cos(d1 * r) * Math.Cos(d2 * r) * b * b))) / r;
    }
    foreach (var name in new[] { "sip3_inverse", "sip3_forward_only", "sip2_fluxlab", "linear_pc_and_cd" })
    {
        var wcs = WcsService.ReadWcs(ReadHdr(Path.Combine(wcsDir, name + ".hdr")));
        Check(wcs is not null, $"{name}: WCS read");
        if (wcs is null) continue;
        Check((wcs.Sip is not null) == name.StartsWith("sip"), $"{name}: SIP terms {(wcs.Sip is null ? "absent" : "present")}");
        double scaleDeg = Math.Sqrt(Math.Abs(wcs.Cd11 * wcs.Cd22 - wcs.Cd12 * wcs.Cd21));
        double worstFwd = 0, worstInv = 0, worstLinearOnly = 0;
        foreach (var line in File.ReadAllLines(Path.Combine(wcsDir, name + ".csv")).Skip(1))
        {
            var f = line.Split(',').Select(s => double.Parse(s, inv)).ToArray();
            var (ra, dec) = WcsService.PixelToSky(wcs, f[0], f[1]);
            double sepDeg = SepDeg(ra, dec, f[2], f[3]);
            worstFwd = Math.Max(worstFwd, sepDeg / scaleDeg);
            var p = WcsService.SkyToPixelExact(wcs, f[2], f[3])!.Value;
            worstInv = Math.Max(worstInv, Math.Sqrt((p.X - f[0]) * (p.X - f[0]) + (p.Y - f[1]) * (p.Y - f[1])));
            var lin = WcsService.SkyToPixelExact(wcs with { Sip = null }, f[2], f[3])!.Value;
            worstLinearOnly = Math.Max(worstLinearOnly, Math.Sqrt((lin.X - f[0]) * (lin.X - f[0]) + (lin.Y - f[1]) * (lin.Y - f[1])));
        }
        Check(worstFwd < 0.01, $"{name}: pixel->sky within 0.01 px of astropy (worst {worstFwd:F4} px)");
        Check(worstInv < 0.01, $"{name}: sky->pixel within 0.01 px of astropy (worst {worstInv:F4} px)");
        Console.WriteLine($"  {name}: worst {worstFwd:F5} / {worstInv:F5} px vs astropy; reading it without SIP would be off by up to {worstLinearOnly:F2} px");
    }
    Console.WriteLine("SIP / WCS checks passed.");
}

// Issue #102: StarFix server mode — reply parsing and the solver-capability test.
{
    var ok = StarFixServerSession.ParseResponse("{\"ok\": true, \"num_detected\": 49, \"num_matched\": 48, \"rms_pixels\": 1.81, \"summary\": {\"pixel_scale_arcsec\": 0.2585}}");
    Check(ok.Ok && ok.Matched == 48 && ok.Detected == 49 && Math.Abs(ok.RmsPixels - 1.81) < 1e-9 && Math.Abs(ok.PixelScaleArcsec - 0.2585) < 1e-9,
          "StarFix server: a solved reply is read");
    var bad = StarFixServerSession.ParseResponse("{\"ok\": false, \"error\": \"Too few stars\"}");
    Check(!bad.Ok && bad.Message == "Too few stars", "StarFix server: a failed reply keeps the solver's error");
    var junk = StarFixServerSession.ParseResponse("Traceback (most recent call last):");
    Check(!junk.Ok && junk.Message.StartsWith("unreadable reply"), "StarFix server: a non-JSON line is a failed frame, not a crash");
    Check(!StarFixServerSession.HelpShowsTrackMode("usage: solve [-h] [--ra RA] [--json] [--server] [file]"),
          "StarFix server: a pre-2.0.0 solver (no --sip) is not used in server mode");
    Check(StarFixServerSession.HelpShowsTrackMode("usage: solve [-h] [--json] [--server] [--sip | --no-sip] [file]"),
          "StarFix server: a 2.0.0 solver is used in server mode");
    Console.WriteLine("StarFix server-mode checks passed.");
}

// Issue #99: AAVSO diagnostics logging — redaction and page summaries.
{
    Check(AavsoExositeService.RedactSetCookie("app1_session=abc123def; expires=Thu, 08 Jan 2027 00:00:00 GMT; HttpOnly; Path=/")
          == "app1_session=[REDACTED]; expires=Thu, 08 Jan 2027 00:00:00 GMT; HttpOnly; Path=/", "AAVSO log: Set-Cookie value hidden, attributes kept");
    Check(AavsoExositeService.RedactSetCookie("token=xyz") == "token=[REDACTED]", "AAVSO log: Set-Cookie without attributes");
    Check(AavsoExositeService.Redact("password", "hunter2") == "[REDACTED]", "AAVSO log: password redacted");
    Check(AavsoExositeService.Redact("csrfmiddlewaretoken", "tok") == "[present]" && AavsoExositeService.Redact("csrfmiddlewaretoken", "") == "[missing]",
          "AAVSO log: CSRF token logged as present/missing");
    Check(AavsoExositeService.Redact("username", "a@b.c") == "[email]" && AavsoExositeService.Redact("username", "ATRA") == "[username (no @)]",
          "AAVSO log: what kind of login it was, never the address");
    Check(AavsoExositeService.Redact("code", "x1") == "[present]" && AavsoExositeService.Redact("id_token", "eyJ") == "[present]" && AavsoExositeService.Redact("state", "") == "[missing]"
          && AavsoExositeService.Redact("site", "12") == "12", "AAVSO log: one-time codes hidden, ordinary fields unchanged");
    var address = AavsoExositeService.RedactUrl("https://apps.aavso.org/callback?code=abc&state=s%3D1&next=/exosite/submit#id_token=eyJ");
    Check(address == "https://apps.aavso.org/callback?code=[present]&state=[present]&next=/exosite/submit#id_token=[present]", "AAVSO log: web addresses without one-time codes: " + address);
    Check(AavsoExositeService.EntryKind("me@example.com") == "email" && AavsoExositeService.EntryKind("ATRA") == "username (no @)", "AAVSO log: entry kind");
    var page = "<html><head><title>Log in | AAVSO</title></head><body><input type=hidden name=csrfmiddlewaretoken value=SECRETTOKEN>" +
               "<div role=\"alert\">  Something   went wrong </div><span class=\"ulp-input-error-message\">Wrong email or password</span>" +
               new string('x', 60000) + "</body></html>";
    var sum = AavsoExositeService.PageSummary(page);
    Check(sum.Contains("title=\"Log in | AAVSO\"") && sum.Contains("Something went wrong") && sum.Contains("Wrong email or password"),
          $"AAVSO log: page summary has title and alerts ({sum})");
    Check(!sum.Contains("SECRETTOKEN") && sum.Length <= 401, "AAVSO log: page summary is short and carries no hidden-input values");
    Check(AavsoExositeService.PageSummary("<html><title>x</title></html>").Contains("no alert text"), "AAVSO log: page with no alerts");
    Console.WriteLine("AAVSO logging checks passed.");
}

// Issue #94: fallback solver — per-frame retry order, per-solver counts, summaries, settings rules.
{
    var calls = new List<string>();
    var mainS = new FakeFrameSolver("ASTAP", f => !f.Contains("hard") && !f.Contains("blank"), calls);
    var fbS   = new FakeFrameSolver("StarFix", f => !f.Contains("blank"), calls);
    var frames = new[] { "f1", "hard2", "f3", "blank4", "hard5" };
    var run = await PlateSolveService.SolveFramesAsync(frames, mainS, fbS, null, CancellationToken.None);
    Check(string.Join(",", calls) == "ASTAP:f1,ASTAP:hard2,StarFix:hard2,ASTAP:f3,ASTAP:blank4,StarFix:blank4,ASTAP:hard5,StarFix:hard5",
          $"fallback: each failed frame is retried at once, no second pass ({string.Join(",", calls)})");
    Check(run.Solved == 4 && run.Failed == 1 && run.SolvedBy["ASTAP"] == 2 && run.SolvedBy["StarFix"] == 2 && run.FirstSolvedPath == "f1",
          "fallback: counts per solver");
    Check(fbS.BeginCalls == 1 && mainS.BeginCalls == 1, "fallback: each solver's run starts once");
    Check(PlateSolveService.SummarizeRun(run, true).StartsWith("4 solved (ASTAP 2, StarFix 2), 1 failed"),
          $"fallback: summary splits counts ({PlateSolveService.SummarizeRun(run, true)})");

    calls.Clear();
    var lazy = new FakeFrameSolver("StarFix", _ => true, calls);
    var run2 = await PlateSolveService.SolveFramesAsync(new[] { "a", "b" }, new FakeFrameSolver("ASTAP", _ => true, calls), lazy, null, CancellationToken.None);
    Check(lazy.BeginCalls == 0 && run2.SolvedBy["StarFix"] == 0, "fallback: not started when no frame needs it");
    Check(PlateSolveService.SummarizeRun(run2, true) == "All 2 frames solved (ASTAP 2, StarFix 0) — no errors.", "fallback: all-solved summary");
    var run3 = await PlateSolveService.SolveFramesAsync(new[] { "a", "hard" }, new FakeFrameSolver("ASTAP", f => f != "hard", calls), null, null, CancellationToken.None);
    Check(run3.Solved == 1 && run3.Failed == 1 && PlateSolveService.SummarizeRun(run3, false).StartsWith("1 solved, 1 failed"), "no fallback: as before");

    using var cts = new CancellationTokenSource();
    var cancelling = new FakeFrameSolver("StarFix", _ => { cts.Cancel(); return false; }, calls);
    bool cancelled = false;
    try { await PlateSolveService.SolveFramesAsync(new[] { "x", "y" }, new FakeFrameSolver("ASTAP", _ => false, calls), cancelling, null, cts.Token); }
    catch (OperationCanceledException) { cancelled = true; }
    Check(cancelled, "fallback: cancel during the fallback stops the run");

    PlateSolveService.SolverConfig Cfg(string s, string fb) => new(s, "", FallbackSolver: fb);
    Check(PlateSolveService.EffectiveFallback(Cfg("ASTAP", "StarFix")) == "StarFix", "fallback: ASTAP → StarFix");
    Check(PlateSolveService.EffectiveFallback(Cfg("StarFix", "StarFix")) is null, "fallback: never the active solver");
    Check(PlateSolveService.EffectiveFallback(Cfg("ASTAP", "None")) is null && PlateSolveService.EffectiveFallback(Cfg("ASTAP", "AstrometryNet")) is null,
          "fallback: None, or an online solver, means no fallback");
    Check(!PlateSolveService.NeedsExotic(Cfg("StarFix", "ASTAP")) && !PlateSolveService.NeedsExotic(Cfg("ASTAP", "None")) &&
          PlateSolveService.NeedsExotic(Cfg("AstrometryNet", "StarFix")) && PlateSolveService.NeedsExotic(Cfg("NextAstro", "None")),
          "EXOTIC is needed only for an online active solver");
    Console.WriteLine("Fallback solver checks passed.");
}


// Issue #96: EXOTIC pre-release update check — version parsing (the GitHub call is checked live by hand).
{
    Check(ExoticPrereleaseCheckService.InstalledHash("4.3.2.dev130+g6efeab8f1.d20260829") == "6efeab8f1", "pre-release check: hash from a dirty-build version");
    Check(ExoticPrereleaseCheckService.InstalledHash("4.3.2.dev234+g202e5a333") == "202e5a333", "pre-release check: hash from a clean-build version");
    Check(ExoticPrereleaseCheckService.InstalledHash("4.3.1") is null, "pre-release check: stable has no hash, no check");
    Check(ExoticPrereleaseCheckService.InstalledHash("4.3.2.dev5") is null, "pre-release check: no hash, no check");
    Check(ExoticPrereleaseCheckService.InstalledHash("4.3.3.dev1+gabcdef12") is null, "pre-release check: only 4.3.2.dev builds");
    var behind = new ExoticPrereleaseCheckService.CheckResult(ExoticPrereleaseCheckService.State.Behind, "a1b2c3d4e5", new DateTime(2026, 12, 20), 7);
    Check(ExoticPrereleaseCheckService.Describe(behind) == "Your EXOTIC pre-release is 7 commits behind the latest dev branch (latest: 2026-12-20).",
          "pre-release check: behind message");

    // The notice is about the EXOTIC in use, and Update waits for a run to end.
    void Set(string field, object? value) => vmType.GetField(field, fields)!.SetValue(mainVm, value);
    var refresh = vmType.GetMethod("ShowExoticPrereleaseNotice", fields)!;
    bool Shown(string active, ExoticPrereleaseCheckService.State state)
    {
        Set("_activeExoticVersion", active);
        Set("_exoticPrereleaseAnswer", ("4.3.2.dev1+gabcdef1", new ExoticPrereleaseCheckService.CheckResult(state, "feed123", null, 3)));
        refresh.Invoke(mainVm, null);
        return mainVm.IsExoticPrereleaseNoticeVisible;
    }
    Set("_cfg", new AppConfig());
    Check(!Shown("4.3.2.dev1+gabcdef1", ExoticPrereleaseCheckService.State.UpToDate), "pre-release notice: none when up to date");
    Check(Shown("4.3.2.dev1+gabcdef1", ExoticPrereleaseCheckService.State.Behind) && mainVm.ExoticPrereleaseNoticeText.Contains("3 commits behind"), "pre-release notice: behind");
    Check(!Shown("4.3.1", ExoticPrereleaseCheckService.State.Behind), "pre-release notice: not while Stable is in use");
    Check(Shown("4.3.2.dev1+gabcdef1", ExoticPrereleaseCheckService.State.NotOnBranch) && mainVm.ExoticPrereleaseNoticeText.Contains("not from the current pre-release branch"),
          "pre-release notice: the branch was rewritten");
    Check(!Shown("4.3.2.dev1+gabcdef1", ExoticPrereleaseCheckService.State.OwnBuild), "pre-release notice: none about a developer's own build");
    mainVm.HideExoticPrereleaseNoticeCommand.Execute(null);
    refresh.Invoke(mainVm, null);
    Check(!mainVm.IsExoticPrereleaseNoticeVisible, "pre-release notice: Not now holds for the session");
    Shown("4.3.2.dev1+gabcdef1", ExoticPrereleaseCheckService.State.Behind);

    var updated = false;
    var told = new List<string>();
    mainVm.UpdateExoticPrereleaseFunc = () => { updated = true; return Task.CompletedTask; };
    mainVm.ShowInfoFunc = (title, _) => { told.Add(title); return Task.CompletedTask; };
    mainVm.IsExoticRunning = true;
    mainVm.UpdateExoticPrereleaseCommand.Execute(null);
    Check(!updated && told.SequenceEqual(["EXOTIC Is Running"]) && mainVm.IsExoticPrereleaseNoticeVisible, "pre-release notice: no update under a running EXOTIC");
    mainVm.IsExoticRunning = false;
    mainVm.UpdateExoticPrereleaseCommand.Execute(null);
    Check(updated && !mainVm.IsExoticPrereleaseNoticeVisible, "pre-release notice: Update works once the run has ended");

    // TransitLab's own update closes it, so it waits as well, for the Archive tab too.
    Set("<Archive>k__BackingField", new ArchiveViewModel());
    Set("_pendingInstallerUpdate", new UpdateInfo("99.0.0", "setup.exe", "http://localhost:1/setup.exe"));
    mainVm.IsUpdateAvailable = true;
    foreach (var (exotic, archive) in new[] { (true, false), (false, true) })
    {
        told.Clear();
        mainVm.IsExoticRunning = exotic; mainVm.Archive.IsRunning = archive;
        mainVm.SelfUpdateNowCommand.Execute(null);
        Check(told is [var title] && title.Contains(exotic ? "EXOTIC" : "Archive") && mainVm is { IsUpdateAvailable: true, IsUpdateDownloading: false },
              $"update of TransitLab: no download during {(exotic ? "an EXOTIC run" : "an archive")}: {string.Join(", ", told)}");
    }
    mainVm.IsExoticRunning = false; mainVm.Archive.IsRunning = false; mainVm.IsUpdateAvailable = false;

    // Python & EXOTIC Setup leaves the installs alone while EXOTIC runs.
    var environment = Directory.CreateTempSubdirectory("tl-setup-test-").FullName;
    var running = true;
    var asked = 0;
    var setup = new ExoticSetupViewModel { IsExoticRunningFunc = () => running, ShowConfirmAsync = (_, _) => { asked++; return Task.FromResult(false); }, BranchUrl = "x" };
    foreach (var name in new[] { "_pythonExe", "_prereleasePythonBaseExe", "_stableVenvPath", "_prereleaseVenvPath" })
        typeof(ExoticSetupViewModel).GetField(name, fields)!.SetValue(setup, environment);
    setup.InstallStableCommand.Execute(null);
    setup.InstallBranchCommand.Execute(null);
    setup.RemoveStableCommand.Execute(null);
    setup.RemovePrereleaseCommand.Execute(null);
    Check(asked == 0 && Directory.Exists(environment) && setup.HeadlineText.StartsWith("EXOTIC is running."), "Setup during a run: nothing is installed or removed");
    running = false;
    setup.InstallStableCommand.Execute(null);
    setup.RemovePrereleaseCommand.Execute(null);
    Check(asked == 1 && !Directory.Exists(environment), "Setup without a run: works as before");
    Console.WriteLine("EXOTIC pre-release check checks passed.");
}

// The diagnostics log gets lines from several threads at once: a solver's warnings, downloads, the UI.
{
    var log = Path.GetTempFileName();
    var path = typeof(SessionLogService).GetField("_logPath", BindingFlags.NonPublic | BindingFlags.Static)!;
    var before = path.GetValue(null);
    path.SetValue(null, log);
    Parallel.For(0, 8, thread => { for (int i = 0; i < 100; i++) SessionLogService.Write($"line {thread}-{i}"); });
    path.SetValue(null, before);
    var lines = File.ReadAllLines(log).Length;
    File.Delete(log);
    Check(lines == 800, $"Diagnostics log: every line of 8 threads is there ({lines} of 800)");
    Console.WriteLine("Diagnostics log checks passed.");
}

// Issue #95: Bayer pattern — header keywords and the pixel check, on synthetic mosaics.
{
    // A sensor with pattern `sensorPat` read top-down; R=3000, G=2000, B=1000 plus noise, plus a
    // smooth background gradient. Returns the array as stored for the given offsets/row order.
    float[,] Mosaic(string sensorPat, int h, int w, int dx, int dy, bool bottomUp, double scale = 1, int seed = 1)
    {
        var rnd = new Random(seed);
        var a = new float[h, w];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int sy = y + dy, sx = x + dx;                       // sensor coordinates of stored pixel (top-down)
                char c = sensorPat[(sy % 2) * 2 + (sx % 2)];
                double v = c == 'R' ? 3000 : c == 'G' ? 2000 : 1000;
                v = 100 + scale * v * (1 + 0.3 * x / w) + rnd.NextDouble() * 40;
                a[bottomUp ? h - 1 - y : y, x] = (float)v;
            }
        return a;
    }
    string Truth(string sensorPat, int dx, int dy, bool bottomUp, int h)
    {
        // Pattern seen at stored (0,0): sensor row of stored row 0 and its neighbour.
        int y0 = bottomUp ? h - 1 + dy : dy, y1 = bottomUp ? h - 2 + dy : dy + 1;
        char At(int r, int c) => sensorPat[(r % 2) * 2 + (c % 2)];
        return new string([At(y0, dx), At(y0, dx + 1), At(y1, dx), At(y1, dx + 1)]);
    }

    Check(BayerPatternService.Shift("RGGB", 1, 0) == "GRBG" && BayerPatternService.Shift("RGGB", 0, 1) == "GBRG" &&
          BayerPatternService.Shift("RGGB", 1, 1) == "BGGR" && BayerPatternService.Shift("GBRG", 2, 2) == "GBRG",
          "Bayer: offsets shift the pattern");
    Check(BayerPatternService.ForStoredArray("RGGB", 0, 0, "BOTTOM-UP", 1000) == "GBRG" &&
          BayerPatternService.ForStoredArray("RGGB", 0, 0, "BOTTOM-UP", 999) == "RGGB" &&
          BayerPatternService.ForStoredArray("RGGB", 0, 0, "TOP-DOWN", 1000) == "RGGB",
          "Bayer: BOTTOM-UP swaps the pattern rows (even height)");

    int ok = 0, cases = 0;
    foreach (var pat in BayerPatternService.Patterns)
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
            foreach (var bu in new[] { false, true })
            {
                cases++;
                const int H = 240, W = 320;
                var px = Mosaic(pat, H, W, dx, dy, bu, seed: cases);
                var d = BayerPatternService.Decide(pat, dx, dy, bu ? "BOTTOM-UP" : "TOP-DOWN", H, px);
                if (d.Pattern == Truth(pat, dx, dy, bu, H) && d.Warning is null && d.Source.Contains("confirmed")) ok++;
                else Console.WriteLine($"  Bayer case {pat} dx={dx} dy={dy} bottomUp={bu}: got {d.Pattern}, expected {Truth(pat, dx, dy, bu, H)} — {d.Source}");
            }
    Check(ok == cases, $"Bayer: header + offsets + row order give the stored pattern, confirmed by the pixels ({ok}/{cases})");

    // Header pattern deliberately wrong (an odd crop the header doesn't mention): the pixels win.
    var crop = Mosaic("RGGB", 240, 320, 1, 0, false);           // stored pattern is GRBG
    var wrong = BayerPatternService.Decide("RGGB", 0, 0, null, 240, crop);
    Check(wrong.Pattern == "GRBG" && wrong.Warning is not null && wrong.Warning.Contains("GRBG"),
          $"Bayer: a wrong header pattern is corrected from the pixels ({wrong.Pattern})");

    // A dark frame (no colour): the check can't tell, so the header pattern stands, and is logged as unconfirmed.
    var dark = new float[240, 320];
    var rnd2 = new Random(7);
    for (int y = 0; y < 240; y++) for (int x = 0; x < 320; x++) dark[y, x] = 500 + (float)(rnd2.NextDouble() * 20);
    var dd = BayerPatternService.Decide("RGGB", 0, 0, null, 240, dark);
    Check(dd.Pattern == "RGGB" && dd.Warning is null && dd.Source.Contains("couldn't confirm"), "Bayer: unclear frame keeps the header pattern");
    // ...but follows the Lights' correction when the header is the same.
    var dRef = BayerPatternService.Decide("RGGB", 0, 0, null, 240, dark, wrong);
    Check(dRef.Pattern == "GRBG" && dRef.Warning is null, "Bayer: an unclear calibration folder follows the Lights' correction");

    // A faint, nearly colourless frame still has to be called right or left alone — never flipped wrongly.
    var faint = Mosaic("GBRG", 240, 320, 0, 0, false, scale: 0.02);
    var df = BayerPatternService.Decide("GBRG", 0, 0, null, 240, faint);
    Check(df.Pattern == "GBRG" && df.Warning is null, $"Bayer: faint frame isn't flipped ({df.Source})");

    // A 12-bit camera stored in 16 bits counts in steps of 16. Its sky (offset 500, level 900) comes with red = blue
    // but for `redMinusBlue`, and with greens that differ by 0.7%, as they do in real sensors.
    float[,] Sky12Bit(string sensorPat, double redMinusBlue, int seed)
    {
        var rnd = new Random(seed);
        double Gauss() => Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble());
        double rb = 0.6 + 0.6 * rnd.NextDouble();
        var a = new float[400, 600];
        for (int y = 0; y < 400; y++)
            for (int x = 0; x < 600; x++)
            {
                int site = (y % 2) * 2 + x % 2;
                char c = sensorPat[site];
                double f = c == 'R' ? rb + redMinusBlue / 2 : c == 'B' ? rb - redMinusBlue / 2 : site < 2 ? 1.0035 : 0.9965;
                double e = 900 * f * (0.85 + 0.3 * x / 600) / 16;                         // electrons, one per step of 16
                e += Math.Sqrt(e + 1.5 * 1.5) * Gauss();
                a[y, x] = (float)(Math.Round((500 + 16 * e) / 16) * 16);
            }
        return a;
    }
    int flipped = 0, corrected = 0;
    for (int seed = 0; seed < 40; seed++)
    {
        var pat = BayerPatternService.Patterns[seed % 4];
        if (BayerPatternService.Decide(pat, 0, 0, null, 400, Sky12Bit(pat, 0, seed)).Pattern != pat) flipped++;
        if (BayerPatternService.Decide(BayerPatternService.Shift(pat, 1, 0), 0, 0, null, 400, Sky12Bit(pat, 0.5, seed)) is
            { Warning: not null } d2 && BayerPatternService.GreenDiagonal(d2.Pattern) == BayerPatternService.GreenDiagonal(pat)) corrected++;
    }
    Check(flipped == 0, $"Bayer: a correct header is never overruled when red equals blue ({flipped} of 40 were)");
    Check(corrected == 40, $"Bayer: a wrong header is still corrected on a sky with color ({corrected}/40)");

    // Darks hold no color, only a faint odd/even pattern from the readout: never a reason to doubt the header.
    int doubted = 0;
    for (int seed = 0; seed < 20; seed++)
    {
        var rnd = new Random(seed);
        var a = new float[400, 600];
        for (int y = 0; y < 400; y++)
            for (int x = 0; x < 600; x++) a[y, x] = (float)Math.Round(500 + (y % 2 + x % 2) * 1.5 + (rnd.NextDouble() - 0.5) * 24);
        if (BayerPatternService.Decide(BayerPatternService.Patterns[seed % 4], 0, 0, null, 400, a).Warning is not null) doubted++;
    }
    Check(doubted == 0, $"Bayer: a dark's readout pattern isn't taken for color ({doubted} of 20 were)");

    // A faint sky over a high offset (300 over 1000): the color is a small part of the level, but clear enough.
    // A nearly gray one, whose greens differ by 1.5%, isn't.
    float[,] FaintSky(double red, double blue, double greens, int seed)
    {
        var rnd = new Random(seed);
        var a = new float[400, 600];
        for (int y = 0; y < 400; y++)
            for (int x = 0; x < 600; x++)
            {
                double e = 300 * (x % 2 == y % 2 ? (y % 2 == 0 ? red : blue) : y % 2 == 0 ? 1 + greens / 2 : 1 - greens / 2);
                a[y, x] = (float)Math.Round(1000 + e + Math.Sqrt(e + 9) * Math.Sqrt(-2 * Math.Log(1 - rnd.NextDouble())) * Math.Cos(2 * Math.PI * rnd.NextDouble()));
            }
        return a;
    }
    int found = 0, overruled = 0;
    for (int seed = 0; seed < 20; seed++)
    {
        if (BayerPatternService.Decide("GRBG", 0, 0, null, 400, FaintSky(0.5, 0.65, 0.007, seed)) is { Pattern: "RGGB" or "BGGR", Warning: not null }) found++;
        if (BayerPatternService.Decide("RGGB", 0, 0, null, 400, FaintSky(0.9, 0.9, 0.015, seed)).Pattern != "RGGB") overruled++;
    }
    Check(found == 20 && overruled == 0, $"Bayer: a faint sky over a high offset still shows a wrong header ({found} of 20), and a gray one overrules none ({overruled} of 20 did)");
    Console.WriteLine("Bayer pattern checks passed.");
}

// Issue #100: Archive — naming, and a real archive / verify / delete round trip in a temp folder.
{
    Check(ArchiveService.BuildName("{Target}_{Date}_{Filters}", "HAT-P-37 b", "2026-12-19", ["V", "SR"], 120, "12_20_2026") == "HAT-P-37 b_2026-12-19_V-SR",
          "archive: {Date} token");
    Check(ArchiveService.BuildName("{Target}_{Night}_{Filters}", "HAT-P-37 b", "2026-12-19", ["V", "SR"], 120, "12_20_2026") == "HAT-P-37 b_2026-12-19_V-SR",
          "archive: name from the pattern");
    Check(ArchiveService.BuildName("{Target}:{Frames}", "a/b", "", [], 7, "") == "a_b_7", "archive: characters not allowed in a file name become _");
    Check(ArchiveService.DateFromFolderName("12_20_2026") == "2026-12-20" && ArchiveService.DateFromFolderName("WASP-12") is null,
          "archive: date from a folder name");

    var root = Path.Combine(Path.GetTempPath(), "tl_archive_test_" + Guid.NewGuid().ToString("N"));
    var night = Path.Combine(root, "src", "WASP-12 b", "12_20_2026");
    Directory.CreateDirectory(Path.Combine(night, "output"));
    try
    {
        // two tiny FITS frames (one .fz name: stored, not compressed) and a result file
        byte[] Fits(string obj, string date)
        {
            var cards = new[] { "SIMPLE  =                    T", "BITPIX  =                    8", "NAXIS   =                    0",
                                $"OBJECT  = '{obj}'", $"DATE-OBS= '{date}'", "END" };
            var hdr = new byte[2880];
            Array.Fill(hdr, (byte)' ');
            for (int i = 0; i < cards.Length; i++) System.Text.Encoding.ASCII.GetBytes(cards[i].PadRight(80)).CopyTo(hdr, i * 80);
            return hdr;
        }
        File.WriteAllBytes(Path.Combine(night, "a.fits"), Fits("WASP-12", "2026-12-20T03:00:00"));
        File.WriteAllBytes(Path.Combine(night, "b.fits.fz"), Fits("WASP-12", "2026-12-20T04:00:00"));
        File.WriteAllText(Path.Combine(night, "output", "AAVSO_report.txt"), "#TYPE=EXOPLANET\n");
        var scan = ArchiveService.Scan(night);
        Check(scan.Target == "WASP-12" && scan.Night == "2026-12-19" && scan.Frames.Count == 2 && scan.Others.Count == 1,
              $"archive: scan reads OBJECT and the evening date ({scan.Target}, {scan.Night})");
        var name = ArchiveService.BuildName(ArchiveService.DefaultPattern, scan.Target!, scan.Night!, scan.Filters, scan.Frames.Count, scan.FolderName);
        var dir = Path.Combine(root, "archive", name);
        var res = ArchiveService.ArchiveAsync(scan, dir, name, scan.Target!, scan.Night!, "test", null, default).GetAwaiter().GetResult();
        Check(res.Ok && File.Exists(Path.Combine(dir, name + "_frames.zip")) && File.Exists(Path.Combine(dir, "output", "AAVSO_report.txt"))
              && File.Exists(Path.Combine(dir, "archive_manifest.txt")) && !File.Exists(Path.Combine(dir, name + "_frames.zip.partial")),
              $"archive: zip, copied results and manifest written ({res.Message})");
        using (var z = System.IO.Compression.ZipFile.OpenRead(Path.Combine(dir, name + "_frames.zip")))
        {
            var fz = z.GetEntry("b.fits.fz");
            Check(fz is not null && fz.CompressedLength == fz.Length, "archive: .fz frames are stored without compression");
        }
        Check(ArchiveService.FindArchived(night, Path.Combine(root, "archive")) == name, "archive: found again by its manifest");
        var (del, changed, kept, failed) = ArchiveService.DeleteOriginals(night, res.ArchivedFiles);
        Check(del == 3 && changed == 0 && kept == 0 && failed == 0 && !Directory.Exists(night), "archive: deleting the originals removes exactly the archived files");
    }
    finally { try { Directory.Delete(root, true); } catch { } }
    Console.WriteLine("Archive checks passed.");
}
await PlateSolveTests.RunAsync();
ArchiveTests.Run();
