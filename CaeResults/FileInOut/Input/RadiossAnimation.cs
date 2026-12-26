using CaeGlobals;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CaeResults
{
    // OpenRadioss FASTMAGI10. Indices in the connectivity refer to this frame's point order.
    public sealed class RadiossAnimation
    {
        public float Time;
        public int[] NodeIds, ElementIds, Ends, Connectivity;
        public string[] PartNames;
        public double[] Points;
        public byte[] States;
        public Dictionary<string, float[]> Vectors { get; } = new();
        public Dictionary<string, float[]> Scalars { get; } = new();
        public readonly record struct Face(int A, int B, int C, int Owner);
        public Face[][] Surfaces;

        public static string[] Files(string folder, string job)
        {
            string prefix = job + "A";
            return Directory.EnumerateFiles(folder).Where(path =>
            {
                string name = Path.GetFileName(path);
                return name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                       Regex.IsMatch(name[prefix.Length..], @"^[0-9]{3,}$");
            }).OrderBy(p => Path.GetFileName(p).Length).ThenBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private sealed class Input(byte[] data)
        {
            private readonly byte[] bytes = data;
            private int offset;
            public ReadOnlySpan<byte> Take(long count)
            {
                if (count < 0 || count > bytes.Length - offset) throw new InvalidDataException(UiText.Get("Incomplete OpenRadioss frame."));
                int start = offset;
                offset += (int)count;
                return bytes.AsSpan(start, (int)count);
            }
            public int Count()
            {
                int n = BinaryPrimitives.ReadInt32BigEndian(Take(4));
                if (n < 0 || n > bytes.Length) throw new InvalidDataException();
                return n;
            }
            public int[] Labels(int count)
            {
                var data = Take(4L * count);
                var result = new int[count];
                for (int i = 0; i < count; i++) result[i] = BinaryPrimitives.ReadInt32BigEndian(data[(4*i)..]);
                return result;
            }
            public float Real()
            {
                float value = BinaryPrimitives.ReadSingleBigEndian(Take(4));
                if (!float.IsFinite(value)) throw new InvalidDataException();
                return value;
            }
            public float[] Reals(int count)
            {
                if (count < 0 || 4L * count > bytes.Length - offset) throw new InvalidDataException();
                var values = new float[count];
                for (int i = 0; i < count; i++) values[i] = Real();
                return values;
            }
            public string[] Names(int count, int width = 81)
            {
                if ((long)count * width > bytes.Length - offset) throw new InvalidDataException();
                var result = new string[count];
                for (int i = 0; i < count; i++) result[i] = Encoding.ASCII.GetString(Take(width)).Split('\0')[0].Trim();
                return result;
            }
        }

        public static float ReadTime(string path)
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[8];
            stream.ReadExactly(header);
            float time = BinaryPrimitives.ReadSingleBigEndian(header[4..]);
            if (BinaryPrimitives.ReadInt32BigEndian(header) != 0x542C || !float.IsFinite(time))
                throw new InvalidDataException(UiText.Get("Unsupported OpenRadioss animation format."));
            return time;
        }

        public static RadiossAnimation Read(byte[] data)
        {
            var f = new RadiossAnimation();
            var r = new Input(data);
            if (r.Count() != 0x542C) throw new InvalidDataException(UiText.Get("Unsupported OpenRadioss animation format."));
            f.Time = r.Real();
            r.Take(3 * 81);
            int[] flags = r.Labels(10);
            if (flags[2] == 0) throw new InvalidDataException(UiText.Get("No solid elements in this frame."));
            int n = r.Count(), shells = r.Count(), parts = r.Count();
            int scalars = r.Count(), shellScalars = r.Count(), vectors = r.Count();
            int tensors = r.Count(), skews = r.Count();
            r.Take(12L * skews);
            f.Points = Array.ConvertAll(r.Reals(checked(3 * n)), x => (double)x);
            r.Take(17L * shells + 54L * parts + 6L * n);
            r.Take(81L * scalars + 4L * n * scalars);
            r.Take(81L * shellScalars + 4L * shells * shellScalars);
            foreach (string name in r.Names(vectors))
            {
                if (name is "Displacement" or "Velocity" or "Acceleration" or "Contact Forces")
                    f.Vectors[name] = r.Reals(3 * n);
                else r.Take(12L * n);
            }
            r.Take(81L * tensors + 12L * shells * tensors);
            if (flags[0] == 1) r.Take(4L * n + 4L * shells);
            f.NodeIds = flags[1] == 1 ? r.Labels(n) : Enumerable.Range(1, n).ToArray();
            if (flags[1] == 1) r.Take(4L * shells);
            if (flags[4] == 1) r.Take(12L * parts);
            int count = r.Count(), groups = r.Count(), fields = r.Count(), solidTensors = r.Count();
            var connectivity = r.Take(32L * count);
            f.States = r.Take(count).ToArray();
            f.Ends = r.Labels(groups);
            if (count == 0 || groups == 0 || f.Ends[^1] != count || f.Ends[0] < 0 || !f.Ends.SequenceEqual(f.Ends.Order()))
                throw new InvalidDataException(UiText.Get("No solid elements in this frame."));
            f.PartNames = r.Names(groups, 50).Select(name => name.Split(':').Last().Trim()).ToArray();
            foreach (string key in r.Names(fields)) f.Scalars[key] = r.Reals(count);
            foreach (string tensor in r.Names(solidTensors))
            {
                if (!tensor.Equals("Stress", StringComparison.OrdinalIgnoreCase)) { r.Take(24L * count); continue; }
                string[] keys = ["S11","S22","S33","S12","S23","S13"];
                var stress = keys.Select(k => f.Scalars[k] = new float[count]).ToArray();
                for (int i = 0; i < count; i++)
                    foreach (var component in stress) component[i] = r.Real();
            }
            if (flags[0] == 1) r.Take(4L * count);
            f.ElementIds = flags[1] == 1 ? r.Labels(count) : Enumerable.Range(1, count).ToArray();
            f.Connectivity = new int[4 * count];
            for (int i = 0; i < count; i++)
            {
                var corners = f.Connectivity.AsSpan(4 * i, 4);
                int unique = 0;
                for (int j = 0; j < 8; j++)
                {
                    int id = BinaryPrimitives.ReadInt32BigEndian(connectivity[(32 * i + 4 * j)..]);
                    if ((uint)id >= n) throw new InvalidDataException();
                    if (corners[..unique].Contains(id)) continue;
                    if (unique == 4) throw new InvalidDataException(UiText.Get("Only tetrahedral solids are supported."));
                    corners[unique++] = id;
                }
                if (unique != 4) throw new InvalidDataException();
            }
            f.Surfaces = new Face[groups][];
            for (int g = 0; g < groups; g++) f.Surfaces[g] = f.Surface(g == 0 ? 0 : f.Ends[g-1], f.Ends[g]);
            return f;
        }

        private Face[] Surface(int begin, int end)
        {
            // Cancel shared faces within each part, preserving faces exposed by erosion.
            var faces = new Dictionary<(int, int, int), Face>();
            void Add(int a, int b, int c, int opposite, int owner)
            {
                if (a > b) (a,b) = (b,a);
                if (b > c) (b,c) = (c,b);
                if (a > b) (a,b) = (b,a);
                if (!faces.Remove((a,b,c)))
                    faces.Add((a,b,c), Inward(Points, 3*a, 3*b, 3*c, 3*opposite) ?
                        new Face(a,c,b,owner) : new Face(a,b,c,owner));
            }
            for (int i = begin; i < end; i++)
            {
                if (States[i] == 0) continue;
                var p = Connectivity.AsSpan(4*i,4);
                Add(p[0],p[1],p[2],p[3],i);
                Add(p[0],p[1],p[3],p[2],i);
                Add(p[0],p[2],p[3],p[1],i);
                Add(p[1],p[2],p[3],p[0],i);
            }
            return faces.Values.ToArray();
        }

        private static bool Inward(double[] p, int a, int b, int c, int d)
        {
            double x = p[b]-p[a], y = p[b+1]-p[a+1], z = p[b+2]-p[a+2];
            double u = p[c]-p[a], v = p[c+1]-p[a+1], w = p[c+2]-p[a+2];
            return (y*w-z*v)*(p[d]-p[a]) + (z*u-x*w)*(p[d+1]-p[a+1]) + (x*v-y*u)*(p[d+2]-p[a+2]) > 0;
        }
    }
}
