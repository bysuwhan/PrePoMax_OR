using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CaeGlobals;
using CaeMesh;
using CaeModel;

namespace FileInOut.Output
{
    // OpenRadioss 2025, one explicit mechanical step. All IDs are local to this export.
    public sealed class RadiossFileWriter
    {
        private readonly FeModel model;
        private readonly RadiossOptions options;
        private readonly DynamicStep step;
        private readonly StringBuilder deck = new();
        private readonly Dictionary<string, int> referenceNodes = new();
        private int functionId, groupId, surfaceId;

        private static void Require(bool valid, string detail)
        {
            if (!valid) throw new CaeException("OpenRadioss: " + UiText.Get(detail));
        }

        private readonly double animationInterval;
        private readonly double targetStep;
        private readonly double stepFactor;

        private RadiossFileWriter(FeModel model, RadiossOptions options)
        {
            this.model = model;
            this.options = options;
            Require(model?.Mesh?.Elements.Count > 0, "A mesh is required.");
            Require(model.Properties.ModelType == ModelType.GeneralModel, "Use a general model.");
            var steps = model.StepCollection.StepsList.Where(s => s.Active).ToArray();
            Require(steps.Length == 1 && steps[0] is DynamicStep, "Use a single dynamic step.");
            step = (DynamicStep)steps[0];
            targetStep = step.HasStepTimeControl ? step.TargetStep : options.TargetStep;
            stepFactor = step.HasStepTimeControl ? step.StepFactor : options.StepFactor;
            Require(step.SolutionProcedure == SolutionProcedureEnum.ExplicitExplicit &&
                    step.TimePeriod > 0 && step.Damping.DampingType == DampingTypeEnum.Off,
                    "Use Explicit/Explicit with a positive duration and no damping.");
            Require(!step.Loads.Values.Any(x => x.Active) && !step.DefinedFields.Values.Any(x => x.Active)
                    && !model.InitialConditions.Values.Any(x => x.Active),
                    "Loads, defined fields and initial conditions are unsupported. Use prescribed displacement.");
            Require(!step.HistoryOutputs.Values.Any(x => x.Active), "Use the OpenRadioss rigid body history settings instead of step history outputs.");
            Require(!(model.CalculixUserKeywords?.Count > 0), "Custom CalculiX keywords are unsupported.");
            animationInterval = step.OutputMode switch
            {
                StepOutputMode.TimeInterval => step.OutputTimeInterval,
                StepOutputMode.EqualIntervals => step.TimePeriod / step.OutputIntervals,
                // Old jobs and increment-based CalculiX steps have no time-based schedule.
                StepOutputMode.Increments => step.TimePeriod / options.Frames,
                _ => throw new NotSupportedException()
            };
            Require(double.IsFinite(animationInterval) && animationInterval > 0 && double.IsFinite(targetStep) && targetStep >= 0 &&
                    stepFactor > 0 && stepFactor <= 1 && options.Idel is 0 or 1 or 2,
                    "Invalid output intervals, time step, scale factor or Idel.");
        }

        public static void Write(string prefix, FeModel model, RadiossOptions options)
        {
            string name = Path.GetFileName(prefix);
            Require(Regex.IsMatch(name, @"\A[A-Za-z0-9_][A-Za-z0-9_-]{0,79}\z"),
                    "Use a job name with letters A-Z, numbers, underscores or hyphens (max 80).");
            var writer = new RadiossFileWriter(model, options);
            writer.Starter(name);
            string engine = writer.Engine(name);
            File.WriteAllText(prefix + "_0000.rad", writer.deck.ToString(), Encoding.ASCII);
            File.WriteAllText(prefix + "_0001.rad", engine, Encoding.ASCII);
        }

        // Engine timing and output settings remain editable after benchmarking.
        public static string BenchmarkKey(FeModel model, RadiossOptions options)
        {
            var writer = new RadiossFileWriter(model, options);
            writer.Starter("Bench");
            using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(
                System.Security.Cryptography.HashAlgorithmName.SHA256);
            foreach (var chunk in writer.deck.GetChunks())
                hash.AppendData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(chunk.Span));
            return Convert.ToHexString(hash.GetHashAndReset());
        }

        private static string Number(double value)
        {
            Require(double.IsFinite(value), "Non-finite numeric input.");
            return value.ToString("G13", CultureInfo.InvariantCulture);
        }

        private void Line(string line) => deck.AppendLine(line);
        private void Title(string title) => Line(Regex.Replace(title, @"[^ -~]", "_")[..Math.Min(title.Length, 80)]);
        private void Card(params object[] fields)
        {
            foreach (object field in fields)
            {
                int width = field is double ? 20 : 10;
                string value = field is double d ? Number(d) : field.ToString();
                Require(value.Length <= width, "Field too wide: " + value);
                deck.Append(value.PadLeft(width));
            }
            deck.AppendLine();
        }

        private void Starter(string name)
        {
            var units = model.UnitSystem.UnitSystemType;
            Require(units is UnitSystemType.MM_TON_S_C or UnitSystemType.M_KG_S_C or UnitSystemType.M_TON_S_C,
                    "Use mm-ton-s, m-kg-s or m-ton-s.");
            Line("#RADIOSS STARTER");
            Line("# OpenRadioss TYPE24 uses automatic stiffness; only friction is read from surface interactions.");
            Line("# Animation output uses the analysis settings, independently of CalculiX field requests.");
            Line("/BEGIN");
            Line(name);
            Card(2025, 0);
            for (int i = 0; i < 2; i++)
                Card("", units == UnitSystemType.M_KG_S_C ? "kg" : "Mg", "", units == UnitSystemType.MM_TON_S_C ? "mm" : "m", "", "s");

            Require(model.GetSectionAssignments(out var assignment, out var sections).Length == 0 &&
                    model.Sections.Values.All(s => !s.Active || s is SolidSection), "Assign solid sections to all elements.");
            var materials = sections.Select(s => s.MaterialName).Distinct().ToList();
            Require(string.IsNullOrEmpty(options.FailureMaterial) || materials.Contains(options.FailureMaterial),
                    "RTCL material not assigned: " + options.FailureMaterial);
            for (int i = 0; i < materials.Count; i++) MaterialCard(model.Materials[materials[i]], i + 1);
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                Line($"/PART/{i + 1}");
                Title(section.Name);
                Card(i + 1, materials.IndexOf(section.MaterialName) + 1, 0);
                Line($"/PROP/SOLID/{i + 1}");
                Title(section.Name);
                Card(24, -1, "", -1, 2, 0, 3, -1, 0.1);
                Card(1.1, 0.05, 0d, 0d, 0d);
                Card(0d, 0.01, 100d, 100d, 0.01);
                Card("", "", 1);
            }

            var mesh = model.Mesh;
            Line("/NODE");
            foreach (var n in mesh.Nodes.Values) Card(n.Id, n.X, n.Y, n.Z);
            int nodeId = mesh.MaxNodeId;
            var constraints = model.Constraints.Values.Where(x => x.Active).ToArray();
            Require(constraints.All(x => x is RigidBody), "Only rigid body constraints are supported.");
            foreach (RigidBody body in constraints)
            {
                var point = mesh.ReferencePoints[body.ReferencePointName];
                Require(referenceNodes.TryAdd(point.Name, ++nodeId), "Duplicate rigid body reference: " + point.Name);
                Card(nodeId, point.X.Value, point.Y.Value, point.Z.Value);
            }
            foreach (var elements in mesh.Elements.Values.GroupBy(e => (Part: assignment[e.Id] + 1, Type: e.GetType())))
            {
                bool quadratic = elements.Key.Type == typeof(ParabolicTetraElement);
                Require(quadratic || elements.Key.Type == typeof(LinearTetraElement), "Unsupported element: " + elements.Key.Type.Name);
                Line($"/TETRA{(quadratic ? 10 : 4)}/{elements.Key.Part}");
                foreach (var e in elements)
                {
                    // Reverse corners 2 and 3 together with the associated midside nodes.
                    var n = e.NodeIds;
                    if (!quadratic) Card(e.Id, n[0], n[2], n[1], n[3]);
                    else
                    {
                        Card(e.Id);
                        Card(n[0], n[2], n[1], n[3], n[6], n[5], n[4], n[7], n[9], n[8]);
                    }
                }
            }
            int rigidId = mesh.MaxElementId;
            bool found = false;
            foreach (RigidBody body in constraints)
            {
                int group = Group(body.RegionName, body.RegionType);
                Line($"/RBODY/{++rigidId}");
                Title(body.Name);
                Card(referenceNodes[body.ReferencePointName], 0, 0, 0, 0d, group, 0, 3, 0);
                Card(0d, 0d, 0d);
                Card(0d, 0d, 0d);
                Card(0, 0);
                if (body.Name == options.RigidBody)
                {
                    found = true;
                    var fields = options.Components.ToUpperInvariant().Split(',', StringSplitOptions.TrimEntries);
                    Require(fields.Distinct().Count() == fields.Length && fields.All(f => f is "FX" or "FY" or "FZ" or "MX" or "MY" or "MZ"),
                            "Select unique rigid body components (FX,FY,FZ,MX,MY,MZ).");
                    Require(!string.IsNullOrWhiteSpace(options.HistoryName), "Enter a history name.");
                    Line("/TH/RBODY/1");
                    Title(options.HistoryName);
                    Card(fields);
                    Card(rigidId);
                }
            }
            Require(found || string.IsNullOrEmpty(options.RigidBody), "Rigid body not found: " + options.RigidBody);
            foreach (var bc in step.BoundaryConditions.Values.Where(b => b.Active)) Boundary(bc);
            int contact = 0;
            foreach (var pair in model.ContactPairs.Values.Where(p => p.Active))
            {
                var interaction = model.SurfaceInteractions[pair.SurfaceInteractionName];
                Require(pair.Method == ContactPairMethod.SurfaceToSurface && !pair.Adjust && !pair.SmallSliding &&
                        interaction.Active && interaction.Properties.All(p => p is Friction ||
                            p is SurfaceBehavior behavior && behavior.PressureOverclosureType is PressureOverclosureEnum.Linear or PressureOverclosureEnum.Hard),
                        "Use surface-to-surface contact with friction and no adjustment or small sliding: " + pair.Name);
                double friction = interaction.Properties.OfType<Friction>().SingleOrDefault()?.Coefficient ?? 0;
                int master = Surface(pair.MasterRegionName);
                int slave = Surface(pair.SlaveRegionName);
                Line($"/INTER/TYPE24/{++contact}");
                Title(pair.Name);
                Card(master, slave, 4, "", "", 0, "", options.Idel);
                Card(0, "", "", 0, 0d, 0d, 0d);
                Card(0d, 0d, 0, 0, 0d);
                Card(0d, friction, "", "", 0d, 0d);
                Card("000", "", "", 5, 0d);
                Card(0, 0, 0d, 0d, "", "", "", 0);
            }
            Line("/END");
        }

        private void MaterialCard(Material mat, int id)
        {
            var props = mat.Properties;
            var elastic = props.OfType<Elastic>().SingleOrDefault()?.YoungsPoissonsTemp;
            var density = props.OfType<Density>().SingleOrDefault()?.DensityTemp;
            var plastic = props.OfType<Plastic>().SingleOrDefault();
            Require(mat.Active && !mat.TemperatureDependent && elastic?.Length == 1 && density?.Length == 1 &&
                    props.All(p => p is Elastic or Density or Plastic or ThermalExpansion or ThermalConductivity or SpecificHeat),
                    "Use constant density, elasticity and optional plasticity: " + mat.Name);
            bool failure = plastic?.Rtcl == true || options.FailureMaterial == mat.Name;
            double epsCal = plastic?.Rtcl == true ? plastic.EpsCal : options.EpsCal;
            Require(!failure || (plastic != null && double.IsFinite(epsCal) && epsCal > 0), "RTCL requires a plastic material and positive EPScal.");
            Line(plastic == null ? $"/MAT/ELAST/{id}" : $"/MAT/PLAS_TAB/{id}");
            Title(mat.Name);
            Card(density[0][0].Value, 0d);
            double modulus = elastic[0][0].Value, poisson = elastic[0][1].Value;
            if (plastic == null) { Card(modulus, poisson); return; }
            double cHard = plastic.Hardening switch
            {
                PlasticHardening.Isotropic => 0d,
                PlasticHardening.Kinematic => 1d,
                PlasticHardening.Combined => Plastic.ValidateCombinedHardening(plastic.CombinedHardening),
                _ => throw new CaeException("Unsupported hardening rule: " + plastic.Hardening)
            };
            Card(modulus, poisson, 0d, 0d, 0d);
            Card(1, 0, cHard, 0d, 0d, 0d);
            Card(0, 0d, 0, 0d, 0d);
            Card(++functionId);
            Card(0d, 0d, 0d, 0d, 0d);
            Card(1d);
            Line($"/FUNCT/{functionId}");
            Title(mat.Name);
            foreach (var row in plastic.StressStrainTemp) Card(row[1].Value, row[0].Value);
            if (failure)
            {
                Line($"/FAIL/RTCL/{id}");
                Card(epsCal, 1, 0d);
            }
        }

        private int Group(string name, RegionTypeEnum type)
        {
            int[] nodes;
            if (type == RegionTypeEnum.ReferencePointName)
            {
                Require(referenceNodes.ContainsKey(name), "Reference point has no active rigid body: " + name);
                nodes = new[] { referenceNodes[name] };
            }
            else nodes = model.Mesh.GetRegionNodeSet(name, type).Labels;
            Require(nodes.Length > 0, "Empty node group: " + name);
            Line($"/GRNOD/NODE/{++groupId}");
            Title(name);
            foreach (var row in nodes.Chunk(10)) Card(row.Cast<object>().ToArray());
            return groupId;
        }

        private void Boundary(BoundaryCondition bc)
        {
            Require(bc.CoordinateSystemName == "Global" && bc is FixedBC or DisplacementRotation,
                    "Use global fixed or displacement/rotation conditions: " + bc.Name);
            bool rigid = bc.RegionType == RegionTypeEnum.ReferencePointName;
            var flags = "000 000".ToCharArray();
            if (bc is FixedBC) flags = (rigid ? "111 111" : "111 000").ToCharArray();
            else
            {
                var displacement = (DisplacementRotation)bc;
                Require(displacement.DistributionName == Distribution.DefaultDistributionName, "Use constant displacement distribution.");
                var dofs = displacement.GetConstrainedDirections();
                var values = displacement.GetConstrainValues();
                for (int i = 0; i < dofs.Length; i++)
                {
                    int axis = dofs[i] - 1;
                    Require(rigid || axis < 3, "Rotation requires a rigid body.");
                    if (values[i] == 0 || double.IsPositiveInfinity(values[i]))
                    {
                        flags[axis < 3 ? axis : axis + 1] = '1';
                        continue;
                    }
                    Require(bc.AmplitudeName != Amplitude.DefaultAmplitudeName && model.Amplitudes[bc.AmplitudeName] is AmplitudeTabular,
                            "Assign a tabular amplitude to " + bc.Name);
                    var amplitude = model.Amplitudes[bc.AmplitudeName];
                    Line($"/FUNCT/{++functionId}");
                    Title(amplitude.Name);
                    foreach (var row in amplitude.TimeAmplitude) Card(row[0] + amplitude.ShiftX, row[1] + amplitude.ShiftY);
                    int id = Group(bc.RegionName, bc.RegionType);
                    Line($"/IMPDISP/{id}");
                    Title(bc.Name);
                    Card(functionId, new[] { "X", "Y", "Z", "XX", "YY", "ZZ" }[axis], 0, 0, id, 0d);
                    Card(1d, values[i], 0d, 1e31);
                }
            }
            if (flags.Contains('1'))
            {
                int id = Group(bc.RegionName, bc.RegionType);
                Line($"/BCS/{id}");
                Title(bc.Name);
                Card(new string(flags), 0, id);
            }
        }

        private int Surface(string name)
        {
            var mesh = model.Mesh;
            var faces = mesh.Surfaces[name].ElementFaces;
            Require(faces?.Count > 0, "Element surface required: " + name);
            Line($"/SURF/SEG/{++surfaceId}");
            Title(name);
            foreach (var face in faces)
                foreach (int id in mesh.ElementSets[face.Value].Labels)
                {
                    var nodes = mesh.Elements[id].GetVtkCellFromFaceName(face.Key);
                    Card("", nodes[0], nodes[1], nodes[2]);
                }
            return surfaceId;
        }

        private string Engine(string name)
        {
            var lines = new List<string>
            {
                "/PRINT/-100/50", $"/RUN/{name}/1", Number(step.TimePeriod), "/PARITH/OFF",
                "/ANIM/DT", "0 " + Number(animationInterval) + " 1",
                "/ANIM/VECT/DISP", "/ANIM/VECT/VEL", "/ANIM/VECT/ACC", "/ANIM/VECT/CONT",
                "/ANIM/VECT/CONT2", "/ANIM/VECT/PCONT", "/ANIM/BRICK/TENS/STRESS",
                "/ANIM/ELEM/EPSP", "/ANIM/ELEM/ENER", "/ANIM/ELEM/VONM", "/ANIM/NODA/DT", "/ANIM/NODA/DMAS"
            };
            if (options.DeletionTime) lines.Add("/ANIM/BRICK/TDEL");
            if (targetStep > 0 || step.HasStepTimeControl)
            {
                // The Engine requires both values even for automatic stepping (zero minimum).
                lines.Add(targetStep > 0 ? "/DT/NODA/CST/0" : "/DT");
                lines.Add(Number(stepFactor) + " " + Number(targetStep));
            }
            // /TFILE takes a time interval. A negligible positive interval requests every
            // completed cycle, including when the stable step varies (Altair Engine troubleshooting).
            lines.AddRange(new[] { "/DT1TET10", "/STOP", "0 0 0 1 1", "/TFILE/4", "1e-30", "/TH/TITLE" });
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }
    }
}
