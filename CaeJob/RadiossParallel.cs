using CaeGlobals;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace CaeJob
{
    public readonly record struct RadiossParallel(int Processes, int Threads)
    {
        public string Mode => Processes == 1 ? "SMP" : Threads == 1 ? "MPI" : "Hybrid";
        public override string ToString() => $"{Processes}×{Threads}";

        public static RadiossParallel[] Parse(string text, int limit)
        {
            var plans = new List<RadiossParallel>();
            foreach (string token in text.Split(',', StringSplitOptions.TrimEntries))
            {
                string[] parts = token.Split(['x', 'X', '×'], StringSplitOptions.TrimEntries);
                int np = 1;
                if (parts.Length > 2 || (parts.Length == 2 && !int.TryParse(parts[0], out np)) ||
                    !int.TryParse(parts[^1], out int nt) || np < 1 || nt < 1 || (long)np * nt > limit)
                    throw new CaeException(UiText.Get("Use processes × threads, e.g. 2×3. Maximum total threads") + ": " + limit);
                plans.Add(new(np, nt));
            }
            return plans.Distinct().ToArray();
        }

        public static string Defaults(int physical, int logical, bool mpi)
        {
            var values = new List<string> { "1" };
            int cores = Math.Min(physical, logical);
            for (int n = 2; n < cores; n += 2) values.Add(n.ToString());
            if (cores > 1 && cores < logical) values.Add(cores.ToString());
            if (logical > 1) values.Add(logical.ToString());
            if (mpi)
            {
                foreach (int n in new[] { physical, logical }.Distinct().Where(x => x > 1 && x <= logical))
                    values.Add(new RadiossParallel(n, 1).ToString());
            }
            return string.Join(", ", values);
        }

        public static string FindMpi()
        {
            var paths = new List<string>();
            string root = Environment.GetEnvironmentVariable("I_MPI_ROOT");
            if (!string.IsNullOrEmpty(root)) paths.Add(Path.Combine(root, "bin"));
            paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                   "PrePoMax_OR", "IntelMPI", "Library", "bin"));
            paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                                   "Intel", "oneAPI", "mpi", "latest", "bin"));
            paths.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'));
            foreach (var path in paths)
            {
                string bin = path.Trim('"');
                if (!Path.IsPathFullyQualified(bin) || !File.Exists(Path.Combine(bin, "impi.dll"))) continue;
                string exe = Path.Combine(bin, "mpiexec.exe");
                if (File.Exists(exe)) return exe;
            }
            return null;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetLogicalProcessorInformationEx(int relationship, IntPtr buffer, ref uint length);

        public static int PhysicalCores()
        {
            // RelationProcessorCore returns one variable-size record per physical core.
            uint length = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref length);
            if (length == 0) return 0;
            IntPtr buffer = Marshal.AllocHGlobal(checked((int)length));
            try
            {
                if (!GetLogicalProcessorInformationEx(0, buffer, ref length)) return 0;
                int cores = 0;
                for (int offset = 0; offset + 8 <= length; cores++)
                {
                    int size = Marshal.ReadInt32(buffer, offset + 4);
                    if (size < 8 || size > length - offset) return 0;
                    offset += size;
                }
                return cores;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }
}
