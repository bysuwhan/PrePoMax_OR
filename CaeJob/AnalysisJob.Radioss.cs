using System;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Linq;
using CaeGlobals;

namespace CaeJob
{
    public partial class AnalysisJob
    {
        [PmxKey(24)] private RadiossOptions _radioss;
        [PmxKey(25)] private string _radiossDirectory;
        [NonSerialized] private object _processLock;

        public RadiossOptions Radioss => _radioss ??= new RadiossOptions();
        public string RadiossDirectory => _radiossDirectory ?? WorkDirectory;
        public static bool IsSinglePrecisionStarter(string starter) =>
            string.Equals(Path.GetFileName(starter), "starter_win64_sp.exe", StringComparison.OrdinalIgnoreCase);

        public static string RadiossEnginePath(string starter, bool mpi = false)
        {
            string suffix = IsSinglePrecisionStarter(starter) ? "_sp" : "";
            string name = mpi ? "engine_win64_impi" : "engine_win64";
            return Path.Combine(Path.GetDirectoryName(starter), name + suffix + ".exe");
        }

        [NonSerialized] private RadiossParallel _runPlan;
        private string EnginePath => RadiossEnginePath(Executable, _runPlan.Processes > 1);

        [NonSerialized] private double _endTimeRadioss;
        [NonSerialized] private volatile int _radiossPercent;
        public int RadiossPercent => _radiossPercent;

        [NonSerialized] private bool _massScalingEnabled;

        public string PrepareRadiossRun(double endTime, double? stepTarget = null, RadiossParallel? plan = null)
        {
            if (_jobStatus == JobStatus.Running) throw new CaeException("OpenRadioss is already running.");
            _runPlan = plan ?? new RadiossParallel(1, NumCPUs);
            if (_runPlan.Processes < 1 || _runPlan.Threads < 1) throw new CaeException("OpenRadioss: invalid CPU count.");
            if (!OnlyCheckModel && _runPlan.Processes > 1 && RadiossParallel.FindMpi() == null)
                throw new CaeException(UiText.Get("Intel MPI runtime not found."));
            _endTimeRadioss = endTime;
            _massScalingEnabled = (stepTarget ?? Radioss.TargetStep) > 0;
            if (!OnlyCheckModel && !File.Exists(EnginePath)) throw new CaeException("Missing " + EnginePath);
            // Isolate restart files and animation sequences, including interrupted runs.
            _radiossDirectory = Path.Combine(WorkDirectory, Name + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fffffff"));
            Directory.CreateDirectory(_radiossDirectory);
            _processLock = new object();
            _radiossPercent = -1;
            _outputFileName = Path.Combine(_radiossDirectory, "solver.log");
            return Path.Combine(_radiossDirectory, Name);
        }

        private void RunRadioss()
        {
            try
            {
                AppendDataToOutput(RadiossDirectory);
                AppendDataToOutput(UiText.Get("OpenRadioss uses its own animation outputs and TYPE24 contact stiffness."));
                if (_massScalingEnabled)
                    AppendDataToOutput(UiText.Get("Mass scaling is enabled. Check added mass in the Engine listing."));
                RunStage("Starter", Executable, "_0000", GetArgument());
                if (!OnlyCheckModel)
                {
                    _radiossPercent = 0;
                    RunStage("Engine", EnginePath, "_0001", "-i " + Name + "_0001.rad");
                }
                lock (_processLock)
                    if (_jobStatus == JobStatus.Running) _jobStatus = JobStatus.OK;
            }
            catch (Exception ex)
            {
                lock (_processLock)
                    if (_jobStatus == JobStatus.Running)
                        _jobStatus = ex is TimeoutException ? JobStatus.TimedOut : JobStatus.Failed;
                AppendDataToOutput(ex.Message);
            }
        }

        internal static ProcessStartInfo RadiossStartInfo(string exe, string arguments, string directory, int threads, int processes = 1)
        {
            string root = Path.GetDirectoryName(Path.GetDirectoryName(exe));
            var start = new ProcessStartInfo(exe, arguments)
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            var env = start.Environment;
            env["OPENRADIOSS_PATH"] = root;
            env["RAD_CFG_PATH"] = Path.Combine(root, "hm_cfg_files");
            env["RAD_H3D_PATH"] = Path.Combine(root, "extlib", "h3d", "lib", "win64");
            env["PATH"] = Path.Combine(root, "extlib", "hm_reader", "win64") + ";" +
                          Path.Combine(root, "extlib", "intelOneAPI_runtime", "win64") + ";" + env["PATH"];
            env["OMP_NUM_THREADS"] = threads.ToString();
            env["KMP_STACKSIZE"] = "400m";

            if (processes > 1)
            {
                string launcher = RadiossParallel.FindMpi();
                if (launcher == null) throw new CaeException(UiText.Get("Intel MPI runtime not found."));
                start.FileName = launcher;
                start.Arguments = $"-localonly -np {processes} \"{exe}\" " + arguments;
                string bin = Path.GetDirectoryName(launcher);
                string mpiRoot = Path.GetDirectoryName(bin);
                env["I_MPI_ROOT"] = mpiRoot;
                env["I_MPI_FABRICS"] = "shm";
                env["PATH"] = string.Join(";", bin, Path.Combine(mpiRoot, "lib"),
                    Path.Combine(mpiRoot, "libfabric", "bin"), env["PATH"]);
            }
            return start;
        }

        private void RunStage(string stage, string exe, string suffix, string arguments)
        {
            var start = RadiossStartInfo(exe, arguments, RadiossDirectory, _runPlan.Threads,
                stage == "Engine" ? _runPlan.Processes : 1);
            AppendDataToOutput(stage + "  " + start.FileName + " " + start.Arguments);
            using var process = new Process { StartInfo = start };
            process.OutputDataReceived += ReceiveRadiossLine;
            process.ErrorDataReceived += ReceiveRadiossLine;
            lock (_processLock)
            {
                if (_jobStatus != JobStatus.Running) throw new OperationCanceledException();
                process.Start();
                _exe = process;
            }
            try
            {
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (!process.WaitForExit(GetRemainingRunTime()))
                    throw new TimeoutException(stage + " timed out.");
                process.WaitForExit(); // Drain both redirected streams before the next stage.
                var listing = Path.Combine(RadiossDirectory, Name + suffix + ".out");
                if (process.ExitCode != 0 || !File.Exists(listing) ||
                    !File.ReadLines(listing).Any(line => line.Trim() == "NORMAL TERMINATION"))
                    throw new CaeException($"{stage} failed (exit {process.ExitCode}). Check {listing}");
                if (stage == "Starter" && !File.Exists(Path.Combine(RadiossDirectory, Name + "_0000_0001.rst")))
                    throw new CaeException("Starter did not create the restart file.");
            }
            finally
            {
                lock (_processLock)
                {
                    _exe = null;
                    if (!process.HasExited) process.Kill(true);
                }
            }
        }

        private void ReceiveRadiossLine(object sender, DataReceivedEventArgs e)
        {
            if (e.Data == null) return;
            if (_radiossPercent >= 0 && _endTimeRadioss > 0 && e.Data.Contains("NC="))
            {
                var match = Regex.Match(e.Data, @"\bT=\s*([\d.E+\-]+)");
                if (double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double time))
                    _radiossPercent = Math.Clamp((int)(100 * time / _endTimeRadioss), 0, 99);
            }
            AppendDataToOutput(e.Data);
        }

        private void StopRadioss(string message)
        {
            if (_processLock == null) return;
            lock (_processLock)
            {
                if (_jobStatus != JobStatus.Running) return;
                _jobStatus = JobStatus.Killed;
                try { if (_exe != null && !_exe.HasExited) _exe.Kill(true); }
                catch (InvalidOperationException) { /* Process exited during cancellation. */ }
            }
            AppendDataToOutput(message);
        }
    }
}
