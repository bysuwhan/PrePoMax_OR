using CaeGlobals;
using CaeMesh;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace CaeResults
{
    public partial class FeResults
    {
        [PmxKey(12)] private int _radiossFrameCount;
        [NonSerialized] private RadiossResults _radiossResults;
        public RadiossResults Radioss => _radiossResults;

        public void RestoreRadiossFrames(PmxContainer container, string name)
        {
            if (_radiossFrameCount == 0) return;
            if (_radiossFrameCount != GetStepIncrementIds(1).Length) throw new InvalidDataException(name);
            _radiossResults = new RadiossResults(container, name, _radiossFrameCount);
        }

        // The fork writes the model and solver units on consecutive lines below /BEGIN.
        private static UnitSystem DeckUnits(string first, UnitSystem fallback)
        {
            string path = System.Text.RegularExpressions.Regex.Replace(first, @"A\d+$", "_0000.rad",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (path == first || !File.Exists(path)) return fallback;
            var lines = File.ReadLines(path).Take(32).Select(line => line.Trim())
                .Where(line => line.Length != 0 && !line.StartsWith("#")).ToArray();
            int i = Array.IndexOf(lines, "/BEGIN");
            if (i < 0 || i + 4 >= lines.Length) return fallback;
            var type = lines[i + 4].Split((char[])null, StringSplitOptions.RemoveEmptyEntries) switch
            {
                ["Mg", "mm", "s"] => UnitSystemType.MM_TON_S_C,
                ["Mg", "m", "s"] => UnitSystemType.M_TON_S_C,
                ["kg", "m", "s"] => UnitSystemType.M_KG_S_C,
                _ => UnitSystemType.Undefined
            };
            return type == UnitSystemType.Undefined || fallback?.UnitSystemType == type ? fallback : new UnitSystem(type);
        }

        public static FeResults ReadRadioss(string[] files, UnitSystem units)
        {
            if (files.Length == 0) throw new CaeException(UiText.Get("No OpenRadioss animation frames found."));
            var result = new FeResults(files[0], DeckUnits(files[0], units)) { _radiossFrameCount = files.Length, _radiossResults = new RadiossResults(files) };
            result.DateTime = File.GetLastWriteTime(files[^1]);
            result.Radioss.Initialize(result);
            string history = System.Text.RegularExpressions.Regex.Replace(files[0], @"A\d+$", "T01",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (history != files[0] && File.Exists(history))
            {
                try { result.GetHistory().Sets.Add("OpenRadioss", RadiossHistory.Read(history, result.UnitSystem)); }
                catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or OverflowException)
                {
                    result.Radioss.HistoryWarning = UiText.Get("Could not read OpenRadioss history.") + " " + ex.Message;
                }
            }
            return result;
        }
    }

    public sealed class RadiossResults
    {
        public const string Plastic = "PLASTIC_STRAIN";
        private readonly string[] files;
        private readonly Dictionary<int, RadiossAnimation> cache = new();
        private readonly Queue<int> order = new();
        private readonly Dictionary<int, Dictionary<(string, string), FieldComponent>> components = new();
        private int capacity = 1;
        private int[] nodeIds, elementIds;
        private static readonly Dictionary<string, string> Vectors = new()
        {
            [FOFieldNames.Disp] = "Displacement", [FOFieldNames.Velo] = "Velocity",
            ["ACCELERATION"] = "Acceleration", ["CONTACT_FORCES"] = "Contact Forces"
        };
        private static readonly Dictionary<string, string> Solids = new()
        {
            [Plastic] = "Plastic Strain", ["VON_MISES"] = "Von Mises",
            ["DELETION_TIME"] = "TIME DELETION ELEMENT", ["SPECIFIC_ENERGY"] = "Specific Energy"
        };
        public string HistoryWarning { get; internal set; }
        public UndeformedModelTypeEnum Overlay { get; set; } = UndeformedModelTypeEnum.None;
        private readonly PmxChunk[] embedded;
        public bool IsEmbedded => embedded != null;
        public int Count => embedded?.Length ?? files.Length;
        internal RadiossResults(PmxContainer container, string name, int count)
        {
            embedded = new PmxChunk[count];
            for (int i = 0; i < count; i++)
                if (!container.TryGetChunk($"radioss/{name}/{i}", out embedded[i]) || !embedded[i].IsIntact())
                    throw new InvalidDataException(name);
        }
        public void StoreFrames(PmxContainer container, string name, int level)
        {
            for (int i = 0; i < Count; i++)
            {
                string key = $"radioss/{name}/{i}";
                if (IsEmbedded && embedded[i].Name == key) container.Add(embedded[i]);
                else container.Add(key, Bytes(i), level);
            }
        }
        private byte[] Bytes(int index) => IsEmbedded ? embedded[index].GetRawBytes() : File.ReadAllBytes(files[index]);

        public HashSet<int> DeletedElements(int inc)
        {
            var frame = Frame(inc);
            var deleted = new HashSet<int>();
            for (int i = 0; i < frame.States.Length; i++)
                if (frame.States[i] == 0) deleted.Add(frame.ElementIds[i]);
            return deleted;
        }
        internal RadiossResults(string[] files) { this.files = files; }

        public RadiossAnimation Frame(int increment)
        {
            lock (cache)
            {
                if (cache.TryGetValue(increment, out var frame)) return frame;
                byte[] raw = Bytes(increment - 1);
                frame = RadiossAnimation.Read(raw);
                if (nodeIds == null)
                {
                    nodeIds = frame.NodeIds;
                    elementIds = frame.ElementIds;
                    capacity = (int)Math.Clamp(192L * 1024 * 1024 / raw.Length, 1, 16);
                }
                else if (!nodeIds.AsSpan().SequenceEqual(frame.NodeIds) || !elementIds.AsSpan().SequenceEqual(frame.ElementIds))
                    throw new InvalidDataException(UiText.Get("The animation mesh changed between frames."));
                if (order.Count >= capacity)
                {
                    int old = order.Dequeue();
                    cache.Remove(old);
                    components.Remove(old);
                }
                order.Enqueue(increment);
                cache.Add(increment, frame);
                components.Add(increment, new());
                return frame;
            }
        }

        internal void Initialize(FeResults result)
        {
            var f = Frame(1);
            var nodes = new Dictionary<int, FeNode>();
            var lookup = new Dictionary<int, int>();
            f.Vectors.TryGetValue("Displacement", out var disp);
            for (int i = 0; i < f.NodeIds.Length; i++)
            {
                int id = f.NodeIds[i];
                double Original(int axis) => f.Points[3*i+axis] - (disp?[3*i+axis] ?? 0);
                nodes.Add(id, new FeNode(id, Original(0), Original(1), Original(2)));
                lookup.Add(id, i);
            }
            var elements = new Dictionary<int, FeElement>();
            int group = 0;
            for (int i = 0; i < f.ElementIds.Length; i++)
            {
                while (i >= f.Ends[group]) group++;
                int id = f.ElementIds[i];
                int[] ids = new int[4];
                for (int j = 0; j < 4; j++) ids[j] = f.NodeIds[f.Connectivity[4*i+j]];
                elements.Add(id, new LinearTetraElement(id, group+1, ids));
            }
            var mesh = new FeMesh(nodes, elements, MeshRepresentation.Results);
            foreach (var pair in mesh.Parts.ToArray())
            {
                var part = pair.Value;
                int g = part.PartId - 1;
                string name = f.PartNames[g];
                if (!string.IsNullOrWhiteSpace(name) && !mesh.Parts.ContainsKey(name) &&
                    name.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_') && char.IsLetter(name[0]))
                {
                    part.Name = name;
                    mesh.Parts.Replace(pair.Key, name, part);
                }
                int begin = g == 0 ? 0 : f.Ends[g - 1];
                part.Visible = f.States.AsSpan(begin, f.Ends[g] - begin).ContainsAnyExcept((byte)255);
            }
            if (!mesh.Parts.Values.Any(p => p.Visible)) foreach (var p in mesh.Parts.Values) p.Visible = true;
            result.SetImportedMesh(mesh, lookup);
            var u = result.UnitSystem;
            float last = float.NegativeInfinity;
            for (int i = 0; i < files.Length; i++)
            {
                int inc = i + 1;
                float time = RadiossAnimation.ReadTime(files[i]);
                if (time < last) throw new InvalidDataException(files[i]);
                last = time;
                void Register(string name, string unit, params string[] names)
                {
                    var field = new Field(name) { DataType = Vectors.ContainsKey(name) ? DataTypeEnum.Vector : DataTypeEnum.Scalar };
                    foreach (string key in names) field.AddComponent(key, null);
                    field.ReadLinkedComponent = key => Nodal(inc, name, key);
                    result.AddField(new FieldData(name) { GlobalIncrementId = inc, StepId = 1, StepIncrementId = inc,
                        StepType = StepTypeEnum.Static, Time = time, MethodId = 1, Unit = unit }, field);
                }
                if (f.Scalars.ContainsKey("Plastic Strain")) Register(Plastic, "-", "PEEQ");
                if (disp != null) Register(FOFieldNames.Disp, u.LengthUnitAbbreviation, "ALL", "U1", "U2", "U3");
                if (f.Scalars.ContainsKey("Von Mises")) Register("VON_MISES", u.PressureUnitAbbreviation, "MISES");
                if (f.Scalars.ContainsKey("S11")) Register("SOLID_STRESS", u.PressureUnitAbbreviation, "S11","S22","S33","S12","S23","S13");
                if (f.Vectors.ContainsKey("Velocity")) Register(FOFieldNames.Velo, u.VelocityUnitAbbreviation, "ALL","V1","V2","V3");
                if (f.Vectors.ContainsKey("Acceleration")) Register("ACCELERATION", u.AccelerationUnitAbbreviation, "ALL","A1","A2","A3");
                if (f.Vectors.ContainsKey("Contact Forces")) Register("CONTACT_FORCES", u.ForceUnitAbbreviation, "ALL","F1","F2","F3");
                if (f.Scalars.ContainsKey("TIME DELETION ELEMENT")) Register("DELETION_TIME", u.TimeUnitAbbreviation, "TDEL");
                if (f.Scalars.ContainsKey("Specific Energy")) Register("SPECIFIC_ENERGY", u.EnergyUnitAbbreviation + "/" + u.MassUnitAbbreviation, "ENER");
            }
            if (!result.HasFieldComponents()) throw new InvalidDataException(files[0]);
        }

        private static float[] ElementValues(RadiossAnimation f, string name, string key)
        {
            if (name == "SOLID_STRESS") return f.Scalars[key];
            return Solids.TryGetValue(name, out string source) ? f.Scalars[source] : null;
        }

        // Only tools asking for nodal values use this projection. Surface contours use the owner element.
        private FieldComponent Nodal(int inc, string name, string key)
        {
            lock (cache)
            {
                var f = Frame(inc);
                if (components[inc].TryGetValue((name,key), out var previous)) return previous;
                var data = new float[f.NodeIds.Length];
                if (Vectors.TryGetValue(name, out var vector))
                {
                    var v = f.Vectors[vector];
                    for (int i = 0; i < data.Length; i++)
                    {
                        int k = i*3;
                        data[i] = key == "ALL" ? (float)Math.Sqrt((double)v[k]*v[k] + (double)v[k+1]*v[k+1] + (double)v[k+2]*v[k+2])
                                              : v[k + key[^1] - '1'];
                    }
                }
                else
                {
                    var source = ElementValues(f, name, key);
                    var count = new int[data.Length];
                    for (int i = 0; i < source.Length; i++)
                    {
                        if (f.States[i] == 0 && name != "DELETION_TIME") continue;
                        for (int j = 0; j < 4; j++)
                        {
                            int n = f.Connectivity[i*4+j];
                            data[n] += source[i];
                            count[n]++;
                        }
                    }
                    for (int i = 0; i < data.Length; i++) if (count[i] > 0) data[i] /= count[i];
                }
                return components[inc][(name,key)] = new FieldComponent(key, data);
            }
        }

        public PartExchangeData Surface(FeResults results, BasePart part, FieldData field)
        {
            var f = Frame(field.StepIncrementId);
            var faces = f.Surfaces[part.PartId - 1];
            var data = new PartExchangeData();
            var raw = ElementValues(f, field.Name, field.Component);
            var nodal = raw == null ? results.GetField(field).GetComponentValues(field.Component) : null;
            int size = faces.Length * 3;
            data.Nodes.Ids = new int[size];
            data.Nodes.Coor = new double[size][];
            data.Nodes.Values = new float[size];
            data.Cells.Ids = new int[faces.Length];
            data.Cells.Types = new int[faces.Length];
            data.Cells.CellNodeIds = new int[faces.Length][];
            int min = 0, max = 0;
            for (int i = 0; i < faces.Length; i++)
            {
                var face = faces[i];
                int start = i*3;
                data.Cells.Ids[i] = f.ElementIds[face.Owner];
                data.Cells.Types[i] = 5;
                data.Cells.CellNodeIds[i] = [start, start+1, start+2];
                for (int j = 0; j < 3; j++)
                {
                    int n = j == 0 ? face.A : j == 1 ? face.B : face.C;
                    int id = f.NodeIds[n], k = start+j;
                    data.Nodes.Ids[k] = id;
                    data.Nodes.Coor[k] = results.Mesh.Nodes[id].Coor;
                    float value = raw == null ? nodal[n] : raw[face.Owner];
                    data.Nodes.Values[k] = value;
                    if (value < data.Nodes.Values[min]) min = k;
                    if (value > data.Nodes.Values[max]) max = k;
                }
            }
            if (size > 0) data.ExtremeNodes = new NodesExchangeData {
                Ids = [data.Nodes.Ids[min], data.Nodes.Ids[max]], Coor = [data.Nodes.Coor[min], data.Nodes.Coor[max]],
                Values = [data.Nodes.Values[min], data.Nodes.Values[max]] };
            return data;
        }
    }
}
