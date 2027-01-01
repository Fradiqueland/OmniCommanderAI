// Load the packaged app in a disposable process. Do not open the microphone,
// create a Form, start a provider or deliver any input to the desktop.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

static class VoiceProbe {
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static Type audio, motor, voice;
    static MethodInfo append;

    static void Check(bool ok, string message) {
        if (!ok) throw new InvalidOperationException(message);
    }
    static object Engine(string name, params object[] args) {
        return motor.GetMethod(name, Static).Invoke(null, args);
    }
    static bool Flag(object stream, string name) {
        return (bool)audio.GetProperty(name).GetValue(stream, null);
    }
    static void Feed(object stream, byte[] data) {
        var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
        try {
            for (int i = 0; i < data.Length && !Flag(stream, "Ended"); i += 1024) {
                var pos = IntPtr.Add(pin.AddrOfPinnedObject(), i);
                append.Invoke(stream, new object[] { pos, Math.Min(1024, data.Length - i) });
            }
        } finally { pin.Free(); }
    }
    static byte[] Capture(byte[] pcm, int pause, int silence) {
        using (var stream = (IDisposable)Activator.CreateInstance(audio, new object[] { pause })) {
            Feed(stream, new byte[32000 * silence]);
            Check(!Flag(stream, "Speaking") && !Flag(stream, "Ended"), "Idle silence activated speech");
            Feed(stream, pcm);
            Feed(stream, new byte[32000 * 4]);
            Check(Flag(stream, "Speaking") && Flag(stream, "Ended"), "Speech or pause not detected");
            return (byte[])audio.GetMethod("Finish").Invoke(stream, null);
        }
    }
    static void Cancel(byte[] wav) {
        var field = motor.GetField("dictation", Static);
        var task = Task.Run(() => {
            try { Engine("Dictate", wav); return false; }
            catch (TargetInvocationException) { return true; }
        });
        var timer = Stopwatch.StartNew();
        while (field.GetValue(null) == null && timer.ElapsedMilliseconds < 8000) Thread.Sleep(5);
        var active = field.GetValue(null) as Process;
        Check(active != null && !active.HasExited, "Expected an active synthetic transcription");
        Engine("Stop");
        Check(task.Wait(10000) && task.Result, "Transcription was not cancelled");
        Console.WriteLine("PASS manual cancellation of active transcription");
    }
    static string Classify(string text) {
        if ((bool)voice.GetMethod("StopPhrase", Static).Invoke(null, new object[] { text })) return "stop";
        if (!(bool)Engine("ClickRequest", text)) return "none";
        // Only a diagnostic for the known targets. This never chooses an action in the app.
        var colors = Regex.Matches(text.ToLowerInvariant(), @"\b(azul|vermelho|verde)\b");
        return colors.Count == 1 ? colors[0].Value : "none";
    }
    static void CompareOutput(byte[] wav, string folder, bool cleanInput, bool previous) {
        string flags = (string)Engine("DictationArguments");
        if (previous) flags = flags.Replace("-of transcript", "-otxt -of -");
        var encoding = Console.InputEncoding;
        using (var p = cleanInput ? (Process)Engine("StartWhisper", flags) :
                   (Process)Engine("Start", Path.Combine(folder, @"whisper\Release\whisper-cli.exe"),
                                   flags, folder, null, null)) {
            Check(encoding.CodePage == Console.InputEncoding.CodePage &&
                  encoding.GetPreamble().SequenceEqual(Console.InputEncoding.GetPreamble()), "Encoding changed");
            var output = p.StandardOutput.ReadToEndAsync();
            var diagnostics = p.StandardError.ReadToEndAsync();
            var prefix = p.StandardInput.Encoding.GetPreamble().Length;
            p.StandardInput.BaseStream.Write(wav, 0, wav.Length);
            p.StandardInput.Close();
            if (!p.WaitForExit(60000)) { p.Kill(); throw new TimeoutException("CLI comparison"); }
            string info = diagnostics.Result;
            var received = Regex.Match(info, @"read (\d+) bytes from stdin");
            Console.WriteLine("{0} CLI exit {1}, text {2}, sent {3}, read {4}, prefix {5}, decode error {6}",
                !cleanInput ? "Original input" : previous ? "Previous output" : "Current", p.ExitCode,
                output.Result.Trim().Length > 0, wav.Length, received.Success ? received.Groups[1].Value : "unknown",
                prefix, info.Contains("failed to read audio"));
            if (cleanInput) Check(prefix == 0 && received.Groups[1].Value == wav.Length.ToString(), "Invalid WAV input");
            if (cleanInput && !previous) Check(p.ExitCode == 0 && output.Result.Trim().Length > 0, "Empty transcript");
        }
    }
    public static void Main(string[] args) {
        var app = Assembly.LoadFrom(args[0]);
        motor = app.GetType("Motor", true);
        voice = app.GetType("Voz", true);
        audio = app.GetType("Audio", true);
        append = audio.GetMethod("Append", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(String.Equals((string)motor.GetField("root", Static).GetValue(null), args[1],
                            StringComparison.OrdinalIgnoreCase), "Unexpected voice runtime path");
        bool export = args.Length == 4 && args[3] == "--compare";
        bool score = args.Length == 4 && args[3] == "--score";
        Check(args.Length == 3 || export || score, "Unexpected voice test mode");
        var before = Directory.GetFiles(args[1], "*", SearchOption.AllDirectories).OrderBy(f => f).ToArray();
        Measure(args[1], args[2], "", export, score);
        if (export || score) {
            foreach (string group in new[] { "extra", "stress-85", "stress-100", "stress-115" })
                Measure(args[1], Path.Combine(args[2], group), group, export, score);
        }
        var after = Directory.GetFiles(args[1], "*", SearchOption.AllDirectories).OrderBy(f => f);
        Check(before.SequenceEqual(after), "Unexpected voice output files");
        if (!score) Console.WriteLine("PASS speech boundaries, 65 s idle, four pauses and transcription after cancellation, no output files in voice module");
    }
    static void Measure(string root, string folder, string group, bool export, bool score) {
        var files = Directory.GetFiles(folder, "*.pcm").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        string prefix = (score ? "Parakeet " : "") + "pt-PT" + (group == "" ? "" : "-" + group);
        int sets = group.StartsWith("stress-") ? 6 : 3;
        int controls = group == "" ? 2 : group == "extra" ? 6 : 8;
        string[] expected = Enumerable.Range(0, sets)
            .SelectMany(n => new[] { "azul", "vermelho", "verde", "stop" })
            .Concat(Enumerable.Repeat("none", controls)).ToArray();
        Check(files.Length == expected.Length, "Unexpected sample count");
        int clicks = 0, stops = 0, wrong = 0, errors = 0;
        int reviewed = 0, missedEligible = 0;
        for (int i = 0; i < files.Length; i++) {
            Check(Path.GetFileName(files[i]) == i.ToString("D2") + "-" + expected[i] + ".pcm", "Fixture order");
            string text;
            if (score) {
                text = File.ReadAllText(files[i] + ".txt");
            } else {
                var pcm = File.ReadAllBytes(files[i]);
                var wav = Capture(pcm, 1300, i == 0 ? 65 : 1);
                if (i == 0 && group == "") {
                    CompareOutput(wav, root, false, false);
                    CompareOutput(wav, root, true, true);
                    CompareOutput(wav, root, true, false);
                    Cancel(wav);
                }
                foreach (int pause in new[] { 800, 2000, 3000 }) {
                    Check(wav.SequenceEqual(Capture(pcm, pause, i == 0 ? 65 : 1)), "Pause changed recorded audio");
                }
                // Export only the synthetic, post-VAD fixtures into the temporary test folder.
                if (export) File.WriteAllBytes(files[i] + ".wav", wav);
                try { text = (string)Engine("Dictate", wav); }
                catch (TargetInvocationException) {
                    errors++;
                    Console.WriteLine("{0} {1:D2} transcription failed", prefix, i);
                    continue;
                }
            }
            string actual = Classify(text);
            // Inspect the automatic path without executing commands. A missed stop
            // can still reach a provider even when no fixture colour was detected.
            string decision = voice.GetMethod("AssessDictation", Static)
                .Invoke(null, new object[] { text.Trim(), true }).ToString();
            if (expected[i] == "stop" && decision == "ReviewMicrophone") reviewed++;
            if (expected[i] == "stop" && decision == "Execute") missedEligible++;
            Check(actual != "stop" || decision == "Stop", "Recognized stop must end listening");
            Check(actual == "stop" || actual == "none" || decision == "Execute", "Unexpected click disposition");
            if (actual == "stop" && !score) Engine("Stop");
            if (actual != "none") {
                if (actual != expected[i]) wrong++;
                else if (actual == "stop") stops++;
                else clicks++;
            }
            Console.WriteLine("{0} {1:D2} expected {2} detected {3}", prefix, i, expected[i], actual);
        }
        Check(errors == 0, "Transcription failures: " + errors);
        Console.WriteLine("{0} matched targets {1}/{2}, stops {3}/{4}, unexpected targets or stops {5}",
                          prefix, clicks, sets * 3, stops, sets, wrong);
        Console.WriteLine("{0} missed stops held for microphone review {1}, eligible for automatic processing {2}",
                          prefix, reviewed, missedEligible);
        Check(wrong == 0, "Unexpected target or stop in synthetic voice test");
        if (clicks != sets * 3 || stops != sets)
            Console.WriteLine("::warning::Incomplete PT-PT recognition. Review missed commands before integration.");
    }
}
