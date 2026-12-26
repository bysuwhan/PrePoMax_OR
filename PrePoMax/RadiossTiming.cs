using CaeGlobals;
using CaeJob;
using CaeModel;
using FileInOut.Output;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PrePoMax
{
    internal record BenchmarkJob(string Name, string Starter, RadiossParallel Plan, RadiossOptions Options)
    {
        public static BenchmarkJob[] Choices(Controller controller)
        {
            var settings = controller.Settings.Solver;
            var jobs = controller.GetAllJobs().Where(j => j.FEMSolver == FEMSolverEnum.OpenRadioss)
                .Select(j => new BenchmarkJob(j.Name, j.ExecutableOverridden ? j.Executable : settings.RadiossExe,
                    settings.RadiossPlan, j.Radioss)).ToArray();
            if (jobs.Length > 0) return jobs;
            return [new BenchmarkJob(UiText.Get("Solver settings"), settings.RadiossExe,
                                     settings.RadiossPlan, new RadiossOptions())];
        }

        public string CacheFile(FeModel model)
        {
            if (!File.Exists(Starter)) throw new CaeException(UiText.Get("Select starter_win64.exe (DP) or starter_win64_sp.exe (SP) in solver settings."));
            string engine = AnalysisJob.RadiossEnginePath(Starter);
            string mpi = AnalysisJob.RadiossEnginePath(Starter, true);
            string id = RadiossFileWriter.BenchmarkKey(model, Options);
            string job = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Name)))[..16];
            return Path.Combine(RadiossTiming.Folder, $"{id}_{job}_{Options.DeletionTime}_{Path.GetFileNameWithoutExtension(engine)}_" +
                $"{File.GetLastWriteTimeUtc(Starter).Ticks}_{File.GetLastWriteTimeUtc(engine).Ticks}_{File.GetLastWriteTimeUtc(mpi).Ticks}.json");
        }
    }

    public sealed record RadiossTiming(double StableIncrement, double Factor, double Minimum, RadiossSample[] Samples)
    {
        internal static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                                     "PrePoMax_OR", "Benchmark");
        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, JsonSerializer.Serialize(this));
            File.Move(temp, path, true);
        }

        public static RadiossTiming Load(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var result = JsonSerializer.Deserialize<RadiossTiming>(File.ReadAllText(path));
                return result is { StableIncrement: > 0, Samples.Length: > 0 } &&
                       result.Samples.All(s => s is { Processes: > 0, Threads: > 0, Increment: > 0, SecondsPerCycle: > 0,
                           Startup: >= 0, SecondsPerFrame: >= 0 }) ? result : null;
            }
            catch (JsonException) { return null; }
        }

        public double Estimate(DynamicStep step, RadiossSample sample)
        {
            double dt = step.StepFactor == Factor && step.TargetStep == Minimum ? sample.Increment :
                        Math.Max(StableIncrement * step.StepFactor, step.TargetStep);
            double intervals = step.OutputMode == StepOutputMode.TimeInterval ?
                Math.Floor(step.TimePeriod / step.OutputTimeInterval) : step.OutputIntervals;
            return sample.Estimate(step.TimePeriod, dt, intervals);
        }

        internal static string Duration(double seconds)
        {
            if (!double.IsFinite(seconds) || seconds < 0) return "—";
            return seconds < 60 ? $"{seconds:N1} s" : seconds < 3600 ? $"{seconds / 60:N1} min" : $"{seconds / 3600:N2} h";
        }
    }
}
