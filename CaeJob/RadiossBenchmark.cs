using CaeGlobals;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace CaeJob
{
    public sealed record RadiossSample(int Threads, int Cycles, double Increment, double Startup,
                                       double SecondsPerCycle, double SecondsPerFrame)
    {
        public int Processes { get; init; } = 1;
        [System.Text.Json.Serialization.JsonIgnore]
        public RadiossParallel Plan => new(Processes, Threads);

        public double Estimate(double period, double increment, double intervals)
        {
            double cycles = Math.Ceiling(period / increment);
            return Startup + cycles * SecondsPerCycle + (1 + Math.Min(cycles, intervals)) * SecondsPerFrame;
        }
    }

    // Uses only private benchmark decks and a single SMP domain, like AnalysisJob.
    public sealed class RadiossBenchmark
    {
        private readonly string starter, engine, directory;
        private readonly string[] original;
        private readonly string input;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public double StableIncrement { get; private set; }

        public RadiossBenchmark(string starter, string directory)
        {
            if (!File.Exists(starter)) throw new CaeException(UiText.Get("Select starter_win64.exe (DP) or starter_win64_sp.exe (SP) in solver settings."));
            this.starter = starter;
            this.directory = directory;
            engine = AnalysisJob.RadiossEnginePath(starter);
            if (!File.Exists(engine)) throw new FileNotFoundException(engine);
            input = Path.Combine(directory, "Bench_0001.rad");
            original = File.ReadAllLines(input);
        }

        private double Run(string exe, string args, string suffix, CancellationToken token, out string listing)
        {
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(directory, "Bench_" + suffix + ".out");
            File.Delete(path);
            int processes = exe == engine ? plan.Processes : 1;
            if (processes > 1) exe = AnalysisJob.RadiossEnginePath(starter, true);
            if (!File.Exists(exe)) throw new FileNotFoundException(exe);
            var info = AnalysisJob.RadiossStartInfo(exe, args, directory, plan.Threads, processes);
            using var process = new Process { StartInfo = info };
            var watch = Stopwatch.StartNew();
            process.Start();
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            try
            {
                while (!process.WaitForExit(100))
                {
                    token.ThrowIfCancellationRequested();
                    if (watch.Elapsed.TotalMinutes > 3) throw new TimeoutException(Path.GetFileName(exe));
                }
            }
            finally
            {
                if (!process.HasExited) { process.Kill(true); process.WaitForExit(); }
            }
            watch.Stop();
            token.ThrowIfCancellationRequested();
            listing = File.Exists(path) ? File.ReadAllText(path) : "";
            if (process.ExitCode != 0 || !listing.Contains("NORMAL TERMINATION"))
            {
                string details = stderr.Result + stdout.Result;
                throw new CaeException(Path.GetFileName(exe) + Environment.NewLine + details[Math.Max(0, details.Length - 700)..]);
            }
            return watch.Elapsed.TotalSeconds;
        }

        private RadiossParallel plan;
        private double probeIo;
        private int probeFrames;

        private static (double io, int frames) OutputCost(string log)
        {
            // The elapsed summary is wall time per MPI process. CPU time sums all threads.
            var summary = Regex.Match(log, @"\*\* ELAPSED TIME \*\*[\s\S]*?#PROC[^\n]+\n\s*1\s+([^\r\n]+)");
            var columns = summary.Groups[1].Value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            int frames = Regex.Matches(log, @"ANIMATION FILE:\s+BenchA\d+\s+WRITTEN").Count;
            if (columns.Length != 9 || frames == 0)
                throw new CaeException(UiText.Get("Cannot read OpenRadioss benchmark results."));
            return (double.Parse(columns[5], Inv), frames);
        }

        private double RunEngine(double duration, bool probe, CancellationToken token, out string listing)
        {
            var lines = (string[])original.Clone();
            lines[Array.IndexOf(lines, "/RUN/Bench/1") + 1] = duration.ToString("G13", Inv);
            lines[Array.IndexOf(lines, "/ANIM/DT") + 1] = "0 " + (duration / 6).ToString("G13", Inv) + " 1";
            if (probe)
            {
                // Measure the unscaled stable increment even if the actual step uses mass scaling.
                int dt = Array.FindIndex(lines, x => x == "/DT" || x == "/DT/NODA/CST/0");
                if (dt < 0) throw new CaeException(UiText.Get("Use an OpenRadioss dynamic step."));
                lines[dt] = "/DT";
                lines[dt + 1] = "0.9 0";
            }
            File.WriteAllLines(input, lines, System.Text.Encoding.ASCII);
            return Run(engine, "-i Bench_0001.rad", "0001", token, out listing);
        }

        private static double Read(string text, string pattern)
        {
            var m = Regex.Match(text, pattern, RegexOptions.Multiline);
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, Inv, out double x) ||
                !double.IsFinite(x) || x <= 0)
                throw new CaeException(UiText.Get("Cannot read OpenRadioss benchmark results."));
            return x;
        }

        public RadiossSample Measure(int count, double period, double factor, double minimum, CancellationToken token, int sampleCycles = 150)
        {
            return MeasurePlan(new RadiossParallel(1, count), period, factor, minimum, token, sampleCycles);
        }

        public RadiossSample MeasurePlan(RadiossParallel setup, double period, double factor, double minimum,
                                         CancellationToken token, int sampleCycles = 150)
        {
            if (setup.Processes < 1 || setup.Threads < 1 || (long)setup.Processes * setup.Threads > Environment.ProcessorCount)
                throw new ArgumentOutOfRangeException(nameof(setup));
            plan = setup;
            int count = plan.Threads;
            double start = Run(starter, $"-i Bench_0000.rad -nt {count} -np {plan.Processes}", "0000", token, out _);
            if (StableIncrement == 0)
            {
                RunEngine(Math.Min(period, 1e-24), true, token, out string probe);
                (probeIo, probeFrames) = OutputCost(probe);
                StableIncrement = Read(probe, @"^\s*0\s+0[.0]+\s+([\d.E+-]+)\s+\w+\s+\d+\s+[-\d.]+%") / 0.9;
            }
            double duration = Math.Min(period, sampleCycles * Math.Max(StableIncrement * factor, minimum));
            double elapsed = RunEngine(duration, false, token, out string log);
            int cycles = (int)Read(log, @"TOTAL NUMBER OF CYCLES\s*:\s*(\d+)");
            double compute = Read(log, @"ELAPSED TIME\s*=\s*([\d.]+)");
            if (Read(log, @"NUMBER OF SPMD DOMAINS\s+(\d+)") != plan.Processes ||
                Read(log, @"NUMBER OF THREADS PER DOMAIN\s+(\d+)") != count)
                throw new CaeException(UiText.Get("Unexpected OpenRadioss thread count."));
            var (io, frames) = OutputCost(log);
            if (cycles < 2 || io < 0 || io >= compute) throw new CaeException(UiText.Get("Benchmark sample too short."));
            // Restart I/O is paid once. Estimate marginal frame cost from the short probe.
            double frameCost = frames > probeFrames ? Math.Clamp((io - probeIo) / (frames - probeFrames), 0, io / frames)
                                                    : io / frames;
            double startup = start + Math.Max(0, elapsed - compute) + io - frameCost * frames;
            return new RadiossSample(count, cycles, duration / cycles, startup, (compute - io) / cycles, frameCost) { Processes = plan.Processes };
        }
    }
}
