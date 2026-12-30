// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CaeGlobals;
using CaeMesh;

namespace CaeResults
{
    public partial class FeResults
    {
        // Variables                                                                                                                
        private const int HarmonicSampleCount = 361;


        // Static methods                                                                                                           
        private static bool IsHistoryComponent(Field source, string name, ComplexResultTypeEnum type)
        {
            if (!source.ContainsComponent(name)) return false;
            if (type == ComplexResultTypeEnum.Real || type == ComplexResultTypeEnum.RealAtAngle) return true;
            bool extrema = type == ComplexResultTypeEnum.Min || type == ComplexResultTypeEnum.Max ||
                           type == ComplexResultTypeEnum.AngleAtMin || type == ComplexResultTypeEnum.AngleAtMax;
            return source.IsComponentInvariant(name) == extrema;
        }
        private static bool HasFieldFilter(ResultFieldOutput definition)
        {
            return definition.Filter1.Type != FieldResultFilterTypeEnum.None ||
                   definition.Filter2.Type != FieldResultFilterTypeEnum.None;
        }
        // A selected midside depends on both ends. Walk back through assignments in reverse order.
        private static void SelectFilterMidsides(Dictionary<int, int> subset, List<(int Mid, int A, int B)> midsides)
        {
            int Include(int index)
            {
                if (!subset.TryGetValue(index, out int position))
                {
                    position = subset.Count;
                    subset.Add(index, position);
                }
                return position;
            }
            int first = midsides.Count;
            for (int i = midsides.Count - 1; i >= 0; i--)
            {
                (int Mid, int A, int B) edge = midsides[i];
                if (subset.TryGetValue(edge.Mid, out int mid))
                    midsides[--first] = (mid, Include(edge.A), Include(edge.B));
            }
            midsides.RemoveRange(0, first);
        }


        // Public methods                                                                                                           
        public string[] GetHistoryComponentNames(string fieldName, ComplexResultTypeEnum type)
        {
            if (!_firstFieldByName.TryGetValue(fieldName.ToUpper(), out FieldData data)) return null;
            Field source = GetComponentSource(data, _fields[data], true);
            string[] names = source.GetComponentNames();
            if (type == ComplexResultTypeEnum.Real || type == ComplexResultTypeEnum.RealAtAngle) return names;
            return Array.FindAll(names, name => IsHistoryComponent(source, name, type));
        }
        public string GetComplexHistoryError(ResultHistoryOutputFromField output)
        {
            if (string.IsNullOrEmpty(output.FieldName)) return "Select a field for the history output.";
            if (output.ComponentNames == null || output.ComponentNames.Length == 0)
                return "Select at least one component for the history output.";
            ComplexResultTypeEnum type = output.ComplexResultType;
            if (!output.Harmonic && type == ComplexResultTypeEnum.Real) return null;
            // A file can contain both static and complex steps, or just a complex displacement alongside
            // real stresses. Check the selected source without switching the displayed representation.
            string field = output.FieldName;
            bool instantaneous = output.Harmonic || type == ComplexResultTypeEnum.RealAtAngle;
            int[] steps = output.StepId < 0 ? GetAllStepIds() : new int[] { output.StepId };
            foreach (int step in steps)
            {
                int[] increments = output.StepIncrementId < 0 ? GetStepIncrementIds(step) : new int[] { output.StepIncrementId };
                foreach (int increment in increments)
                {
                    if (instantaneous)
                    {
                        if (HasComplexSource(field, step, increment)) return null;
                    }
                    else if (TryGetStoredComplexFields(field, step, increment, out Field real, out _, out _))
                    {
                        foreach (string name in output.ComponentNames)
                        {
                            if (!IsHistoryComponent(real, name, type))
                                return $"The component '{name}' of field '{field}' is unavailable for {type}.";
                        }
                        return null;
                    }
                }
            }
            return $"Field '{field}' has no complex data for the requested representation in the selected increments.";
        }
        public NodesExchangeData GetHarmonicFrameNodes(BasePart part, int[] nodeIds, FieldData fieldData, float scale, float angle)
        {
            NodesExchangeData nodes = SampleHarmonicNodes(part, nodeIds, fieldData, scale, angle);
            if (nodes != null) return nodes;
            //
            // Derived results and mixed real and complex sources still need the complete view.
            ComplexResultTypeEnum complexResultType = ComplexResultType;
            float complexAngleDeg = ComplexAngleDeg;
            try
            {
                SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, angle, fieldData);
                return GetDeformedNodes(part, nodeIds, fieldData, scale);
            }
            finally
            {
                SetComplexResultTypeAndAngle(complexResultType, complexAngleDeg, fieldData);
            }
        }
        public float GetMaxHarmonicDeformation(int stepId, int incrementId)
        {
            string name = _deformationFieldOutputName;
            if (!TryGetStoredComplexFields(name, stepId, incrementId, out Field real, out Field imaginary, out _))
                return GetMaxDeformation(stepId, incrementId);
            string[] components = GetDeformationFieldOutputComponentNames(name);
            float[][] r = new float[3][];
            float[][] i = new float[3][];
            for (int j = 0; j < 3; j++)
            {
                r[j] = real.GetComponentValues(components[j]);
                i[j] = imaginary.GetComponentValues(components[j]);
                if (r[j] == null || i[j] == null) return -float.MaxValue;
            }
            // The peak squared length of R cos(a) - I sin(a) is the larger eigenvalue of the
            // 2 by 2 Gram matrix. This includes peaks between frames and does not change the view.
            double maximum = 0;
            bool[] outside = GetResultNodesOutsideMesh(r[0].Length);
            for (int index = 0; index < r[0].Length; index++)
            {
                if (index < outside.Length && outside[index]) continue;
                double rr = 0;
                double ii = 0;
                double ri = 0;
                for (int j = 0; j < 3; j++)
                {
                    double x = r[j][index];
                    double y = i[j][index];
                    rr += x * x;
                    ii += y * y;
                    ri += x * y;
                }
                double difference = rr - ii;
                double peak = (rr + ii + Math.Sqrt(difference * difference + 4 * ri * ri)) / 2;
                if (peak > maximum && double.IsFinite(peak)) maximum = peak;
            }
            return (float)Math.Sqrt(maximum);
        }


        // Private methods                                                                                                          
        private bool TryGetHarmonicPointDisplacement(FeReferencePoint point, int step, int increment, Field real, Field imaginary,
                                                     out double[] displacement, out bool[] computed, out double all)
        {
            displacement = null;
            all = double.NaN;
            computed = null;
            // Small-rotation fitting is linear. Fit both parts before taking a magnitude, phase or extremum.
            string[] names = GetDeformationFieldOutputComponentNames(FOFieldNames.Disp);
            if (!TryGetReferencePointDisplacement(point, step, increment, GetDeformationComponents(real, names),
                                                  out double[] r, out computed) ||
                !TryGetReferencePointDisplacement(point, step, increment, GetDeformationComponents(imaginary, names),
                                                  out double[] i, out _)) return false;
            ComplexResultTypeEnum type = _complexResultType;
            if (type == ComplexResultTypeEnum.Phase || type == ComplexResultTypeEnum.Magnitude)
            {
                displacement = new double[3];
                for (int j = 0; j < 3; j++)
                    displacement[j] = type == ComplexResultTypeEnum.Phase ? Tools.GetComplexPhaseDeg(r[j], i[j])
                                                                          : Tools.GetComplexMagnitude(r[j], i[j]);
                return true;
            }
            // Only ALL exists in the extrema views. Match the field's one-degree grid and first tied angle.
            bool maximum = type == ComplexResultTypeEnum.Max || type == ComplexResultTypeEnum.AngleAtMax;
            float best = maximum ? float.NegativeInfinity : float.PositiveInfinity;
            int first = 0;
            for (int angle = 0; angle < HarmonicSampleCount; angle++)
            {
                HarmonicProjection projection = HarmonicProjection.FromDegrees(angle);
                double x = projection.Evaluate(r[0], i[0]);
                double y = projection.Evaluate(r[1], i[1]);
                double z = projection.Evaluate(r[2], i[2]);
                float norm = (float)Math.Sqrt(x * x + y * y + z * z);
                if (maximum ? norm > best : norm < best)
                {
                    best = norm;
                    first = angle;
                }
            }
            all = type == ComplexResultTypeEnum.AngleAtMax || type == ComplexResultTypeEnum.AngleAtMin ? first : best;
            return true;
        }
        // Interior probes and animation anchors may request just one node from a large mesh.
        private NodesExchangeData SampleHarmonicNodes(BasePart part, int[] ids, FieldData data, float scale, float angle)
        {
            if (!data.Valid || data.StepIncrementId == 0 || ids.Length == 0 || _resultFieldOutputs.ContainsKey(data.Name))
                return null;
            int step = data.StepId;
            int increment = data.StepIncrementId;
            if (!TryGetStoredComplexFields(data.Name, step, increment, out Field real, out Field imaginary, out _) ||
                !TryGetRotationComponents(real, out string[] names, true)) return null;
            //
            int[] indices = new int[ids.Length];
            int last = -1;
            for (int j = 0; j < ids.Length; j++)
            {
                if (!TryGetResultNodeId(ids[j], out indices[j])) return null;
                last = Math.Max(last, indices[j]);
            }
            HarmonicProjection projection = HarmonicProjection.FromDegrees(angle);
            float[][] Project(Field r, Field i, string[] components)
            {
                float[][] values = new float[components.Length][];
                void Evaluate(int j)
                {
                    float[] x = r.GetComponentValues(components[j]);
                    float[] y = i.GetComponentValues(components[j]);
                    if (x == null || y == null || last >= x.Length || last >= y.Length) return;
                    float[] output = new float[indices.Length];
                    for (int k = 0; k < indices.Length; k++)
                        output[k] = projection.Evaluate(x[indices[k]], y[indices[k]]);
                    values[j] = output;
                }
                if (indices.Length >= 16384) Parallel.For(0, components.Length, Evaluate);
                else
                {
                    for (int j = 0; j < components.Length; j++) Evaluate(j);
                }
                return Array.IndexOf(values, null) < 0 ? values : null;
            }
            //
            float[][] samples = Project(real, imaginary, names);
            if (samples == null) return null;
            float[][] deformation = null;
            if (scale != 0)
            {
                string name = _deformationFieldOutputName;
                string[] components = GetDeformationFieldOutputComponentNames(name);
                if (components == null) return null;
                if (data.Name == name && names.SequenceEqual(components)) deformation = samples;
                else if (TryGetStoredComplexFields(name, step, increment, out Field r, out Field i, out _))
                    deformation = Project(r, i, components);
                if (deformation == null) return null;
            }
            //
            NodesExchangeData nodes = new NodesExchangeData();
            nodes.FlatCoor = GetFrameCoordinates(part, ids, scale, deformation, true);
            int index = Array.IndexOf(names, data.Component);
            if (index >= 0)
            {
                nodes.Values = samples[index];
                nodes.ResultField = new ResultFieldExchangeData
                {
                    Type = names.Length == 3 ? ResultFieldTypeEnum.Vector : ResultFieldTypeEnum.SymmetricTensor,
                    ValueMode = ResultFieldValueModeEnum.Direct,
                    ComponentIndex = index,
                    ComponentValues = samples
                };
            }
            else
            {
                Field field = new Field(data.Name);
                for (int i = 0; i < names.Length; i++) field.AddComponent(names[i], samples[i]);
                field.PrepareInvariants();
                nodes.Values = field.GetComponentValues(data.Component);
            }
            return nodes;
        }
        private static Field GetImaginaryModeDisplacement(Field real, Field polar)
        {
            // In a Coriolis solve CalculiX can write DISP and PDISP without DISPI. Keep the more precise
            // real component and derive only its missing partner from the amplitude and phase in degrees.
            if (polar == null) return null;
            Field imaginary = new Field(FOFieldNames.DispI);
            imaginary.FromPolarMode = true;
            for (int i = 1; i <= 3; i++)
            {
                string component = "U" + i;
                float[] values = real.GetComponentValues(component);
                float[] magnitude = polar.GetComponentValues("MAG" + i);
                float[] phase = polar.GetComponentValues("PHA" + i);
                if (values == null || magnitude?.Length != values.Length || phase?.Length != values.Length) return null;
                float[] result = new float[values.Length];
                for (int j = 0; j < result.Length; j++)
                {
                    if (magnitude[j] == 0 && values[j] != 0) return null;
                    result[j] = HarmonicProjection.FromDegrees(phase[j]).Evaluate(0, -magnitude[j]);
                }
                imaginary.AddComponent(component, result);
            }
            return imaginary;
        }
        private bool TryGetStoredComplexFields(string sourceName, int stepId, int incrementId, out Field realField,
                                                out Field imaginaryField, out List<ResultFieldOutput> transforms)
        {
            realField = null;
            imaginaryField = null;
            transforms = null;
            // A second transformation acts on the first one's local components. Follow the definitions
            // back to the stored rectangular pair and apply each rotation in the order it was defined.
            while (_resultFieldOutputs.TryGetValue(sourceName, out ResultFieldOutput definition))
            {
                sourceName = GetRotationSourceName(definition);
                if (sourceName == null) return false;
                if (transforms == null) transforms = new List<ResultFieldOutput>();
                if (transforms.Count >= _resultFieldOutputs.Count) return false;
                transforms.Add(definition);
            }
            transforms?.Reverse();
            string[] names = ComplexFieldNames.FirstOrDefault(group => group[0] == sourceName);
            if (names == null) return false;
            realField = GetField(new FieldData(names[1], null, stepId, incrementId), false);
            imaginaryField = GetField(new FieldData(names[2], null, stepId, incrementId), false);
            return realField != null && imaginaryField != null;
        }
        private Field GetLocalExtrema(ResultFieldOutput output, FieldData data)
        {
            if (!TryGetStoredComplexFields(data.Name, data.StepId, data.StepIncrementId, out Field real, out Field imaginary,
                                            out List<ResultFieldOutput> transforms))
                return null;
            Field result = real.CreateComplexOutput(real.Name, true, float.NaN);
            string[] components = result.GetComponentNames();
            float[][] values = new float[components.Length][];
            for (int i = 0; i < components.Length; i++) values[i] = result.GetComponentValues(components[i]);
            if (transforms == null) transforms = new List<ResultFieldOutput>();
            transforms.Add(output);
            //
            bool maximum = _complexResultType == ComplexResultTypeEnum.Max || _complexResultType == ComplexResultTypeEnum.AngleAtMax;
            bool angle = _complexResultType == ComplexResultTypeEnum.AngleAtMax ||
                         _complexResultType == ComplexResultTypeEnum.AngleAtMin;
            if (transforms.Exists(HasFieldFilter))
            {
                // A filter acts on each instantaneous invariant. Filtering angles or peak values would
                // mix different instants from neighbouring nodes and can yield non-integer peak angles.
                Field peaks = angle ? real.CreateComplexOutput(real.Name, true, float.NaN) : result;
                bool success = SampleHarmonicFields(real, imaginary, transforms, null, components, (current, sample) =>
                {
                    for (int c = 0; c < components.Length; c++)
                    {
                        float[] samples = current.GetComponentValues(components[c]);
                        float[] best = peaks.GetComponentValues(components[c]);
                        for (int i = 0; i < samples.Length; i++)
                        {
                            float value = samples[i];
                            if (float.IsNaN(value)) continue;
                            if (float.IsNaN(best[i]) || (maximum ? value > best[i] : value < best[i]))
                            {
                                best[i] = value;
                                if (angle) values[c][i] = sample;
                            }
                        }
                    }
                });
                return success ? result : null;
            }
            if (!HasShellResultData()) return null;
            int[] nodes = _shellResultData.GetNodeElements(_mesh).Keys.ToArray();
            int workers = Math.Min(Environment.ProcessorCount, (nodes.Length + 127) / 128);
            var samplers = new Func<int, int, float[][]>[workers];
            for (int i = 0; i < workers; i++)
            {
                samplers[i] = CreateHarmonicSampler(real, imaginary, transforms, components, true);
                if (samplers[i] == null) return null;
            }
            Parallel.For(0, workers, worker =>
            {
                for (int i = worker; i < nodes.Length; i += workers)
                {
                    if (!TryGetResultNodeId(nodes[i], out int index)) continue;
                    float[][] curves = samplers[worker](nodes[i], index);
                    if (curves == null) continue;
                    for (int c = 0; c < curves.Length; c++)
                    {
                        float[] curve = curves[c];
                        int best = 0;
                        for (int j = 1; j < curve.Length; j++)
                        {
                            if (maximum ? curve[j] > curve[best] : curve[j] < curve[best]) best = j;
                        }
                        values[c][index] = angle && !float.IsNaN(curve[best]) ? best : curve[best];
                    }
                }
            });
            return result;
        }
        private void CollectHarmonicHistory(int[] nodeIds, ResultHistoryOutputFromField output,
                                            IList<HistoryResultComponent> components,
                                            HistoryResultFilterTypeEnum reduction = HistoryResultFilterTypeEnum.None)
        {
            if (reduction != HistoryResultFilterTypeEnum.None)
            {
                string name = reduction.ToString();
                foreach (HistoryResultComponent component in components)
                    component.Entries.Add(name, new HistoryResultEntries(name, false));
            }
            if (TryGetHarmonicHistory(nodeIds, output, components, reduction)) return;
            if (TryGetPlyHistory(nodeIds, output, components, reduction)) return;
            List<(string Name, int Position)> selected = GetHarmonicNodes(nodeIds, null, reduction);
            if (selected.Count == 0) return;
            FieldData data = GetFieldData(output.FieldName, components[0].Name, output.StepId, output.StepIncrementId);
            // Derived outputs without their own real and imaginary parts need the result field at each
            // angle. Read all requested components before replacing it with the next instantaneous field.
            ComplexResultTypeEnum previousType = _complexResultType;
            float previousAngle = _complexAngleDeg;
            try
            {
                for (int angle = 0; angle < HarmonicSampleCount; angle++)
                {
                    SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, angle, data);
                    Field field = GetField(data);
                    if (field == null || (output.ComplexResultType != ComplexResultTypeEnum.Real && !field.Complex)) continue;
                    foreach (HistoryResultComponent component in components)
                    {
                        float[] values = field.GetComponentValues(component.Name);
                        if (values != null) AddHarmonicSample(component, angle, values, selected, reduction);
                    }
                }
            }
            finally
            {
                SetComplexResultTypeAndAngle(previousType, previousAngle);
            }
        }
        private List<(string Name, int Position)> GetHarmonicNodes(int[] nodeIds, Dictionary<int, int> subset,
                                                                    HistoryResultFilterTypeEnum reduction)
        {
            var selected = new List<(string Name, int Position)>(nodeIds.Length);
            foreach (int id in nodeIds)
            {
                if (!TryGetResultNodeId(id, out int index)) continue;
                if (subset != null) subset.TryAdd(index, subset.Count);
                string name = reduction == HistoryResultFilterTypeEnum.None ? id.ToString() : null;
                selected.Add((name, subset == null ? index : subset[index]));
            }
            return selected;
        }
        private static void AddHarmonicSample(HistoryResultComponent component, int angle, float[] values,
                                              List<(string Name, int Position)> selected, HistoryResultFilterTypeEnum reduction)
        {
            if (reduction == HistoryResultFilterTypeEnum.None)
            {
                foreach (var node in selected)
                {
                    HistoryResultEntries entry = component.Entries[node.Name];
                    if (angle == 0) entry.EnsureAdditionalCapacity(HarmonicSampleCount);
                    entry.Add(angle, values[node.Position]);
                }
            }
            else
            {
                // A filtered field or a ply output may need many other nodes. Only the original selection
                // contributes to the sum, in its original order, after computing the requested scalar.
                double sum = 0;
                foreach (var node in selected) sum += values[node.Position];
                HistoryResultEntries entry = component.Entries.GetValueByIndex(0);
                if (angle == 0) entry.EnsureAdditionalCapacity(HarmonicSampleCount);
                entry.Add(angle, reduction == HistoryResultFilterTypeEnum.Average ? sum / selected.Count : sum);
            }
        }
        private bool TryGetPlyHistory(int[] nodeIds, ResultHistoryOutputFromField output, IList<HistoryResultComponent> components,
                                      HistoryResultFilterTypeEnum reduction)
        {
            if (!_resultFieldOutputs.TryGetValue(output.FieldName, out ResultFieldOutput definition) ||
                !HasShellResultData() || HasFieldFilter(definition)) return false;
            var plane = definition as ResultFieldOutputShellPlaneStress;
            var failure = definition as ResultFieldOutputCompositeFailure;
            if (plane == null && failure == null) return false;
            string source = plane != null ? plane.FieldName : failure.FieldName;
            ShellInPlaneQuantityEnum quantity = plane != null ? plane.Quantity : failure.Quantity;
            if (!TryGetStoredComplexFields(source, output.StepId, output.StepIncrementId, out Field real, out Field imaginary,
                                           out List<ResultFieldOutput> transforms) ||
                !TryGetRotationComponents(real, out string[] names) || names.Length != 6 ||
                FOFieldNames.IsStrain(real.Name) != (quantity != ShellInPlaneQuantityEnum.Stress)) return false;
            //
            // The direction cutoff depends on the maximum shear over the field. The layer extrema depend
            // on all plies of the incident elements. Local stresses and criteria only need the selected nodes.
            string[] outputs = definition.GetComponentNames();
            int[] columns = new int[components.Count];
            bool global = false;
            for (int i = 0; i < columns.Length; i++)
            {
                columns[i] = Array.IndexOf(outputs, components[i].Name);
                if (columns[i] < 0) return false;
                if (plane != null ? components[i].Name == ResultFieldOutputShellPlaneStress.ComponentAngle : columns[i] >= 3)
                    global = true;
            }
            var subset = global ? null : new Dictionary<int, int>();
            List<(string Name, int Position)> selected = GetHarmonicNodes(nodeIds, subset, reduction);
            if (selected.Count == 0) return true;
            var materials = new List<(int Position, string Name)>();
            if (failure != null || quantity == ShellInPlaneQuantityEnum.PlaneStressFromStrain)
            {
                foreach (var entry in _shellResultData.GetNodeElements(_mesh))
                {
                    if (!TryGetResultNodeId(entry.Key, out int index)) continue;
                    if (subset == null || subset.TryGetValue(index, out index))
                        materials.Add((index, entry.Value[0].MaterialName));
                }
            }
            //
            int length = subset == null ? real.GetComponentValues(names[0]).Length : subset.Count;
            float[][] values = new float[outputs.Length][];
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = new float[length];
                if (failure != null) Array.Fill(values[i], float.NaN);
            }
            float[][] axes = new float[6][];
            if (transforms == null) transforms = new List<ResultFieldOutput>();
            transforms.Add(definition);
            return SampleHarmonicFields(real, imaginary, transforms, subset, names, (current, angle) =>
            {
                for (int i = 0; i < axes.Length; i++) axes[i] = current.GetComponentValues(names[i]);
                if (quantity == ShellInPlaneQuantityEnum.PlaneStressFromStrain)
                    foreach (var item in materials) SetPlyStress(axes, item.Position, item.Name);
                if (plane != null) ComputeShellPlaneComponents(axes, values);
                else
                {
                    foreach (var item in materials)
                        SetPlyFailure(axes, values, item.Position, item.Name, failure.Criterion);
                    if (global)
                    {
                        for (int i = 3; i < values.Length; i++) Array.Fill(values[i], float.NaN);
                        SetExtremesOverLayers(values[0], values[1], values[3], values[4], values[5]);
                    }
                }
                for (int i = 0; i < components.Count; i++)
                    AddHarmonicSample(components[i], angle, values[columns[i]], selected, reduction);
            });
        }
        private bool TryGetHarmonicHistory(int[] nodeIds, ResultHistoryOutputFromField output,
                                           IList<HistoryResultComponent> components,
                                           HistoryResultFilterTypeEnum reduction)
        {
            string[] names = new string[components.Count];
            for (int i = 0; i < names.Length; i++) names[i] = components[i].Name;
            Func<int, int, float[][]> sample;
            bool stored = TryGetStoredComplexFields(output.FieldName, output.StepId, output.StepIncrementId, out Field real,
                                                       out Field imaginary, out List<ResultFieldOutput> transforms);
            if (!stored)
            {
                if (output.ComplexResultType != ComplexResultTypeEnum.Real) return false;
                sample = CreateDerivedSampler(output.FieldName, names, output.StepId, output.StepIncrementId, 0);
            }
            else if (transforms != null && transforms.Exists(HasFieldFilter))
            {
                var subset = new Dictionary<int, int>();
                List<(string Name, int Position)> selected = GetHarmonicNodes(nodeIds, subset, reduction);
                if (selected.Count == 0) return true;
                return SampleHarmonicFields(real, imaginary, transforms, subset, names, (current, angle) =>
                {
                    foreach (HistoryResultComponent component in components)
                    {
                        float[] values = current.GetComponentValues(component.Name);
                        if (values != null) AddHarmonicSample(component, angle, values, selected, reduction);
                    }
                });
            }
            else sample = CreateHarmonicSampler(real, imaginary, transforms, names, nodeIds.Length > 1);
            if (sample == null) return false;
            float[][] curves = null;
            double[][] sums = null;
            int contributors = 0;
            if (reduction != HistoryResultFilterTypeEnum.None)
            {
                sums = new double[components.Count][];
                for (int i = 0; i < sums.Length; i++) sums[i] = new double[HarmonicSampleCount];
            }
            foreach (int id in nodeIds)
            {
                if (!TryGetResultNodeId(id, out int index)) continue;
                curves = sample(id, index);
                if (curves == null)
                {
                    if (stored) continue;
                    // Undo only the cycles added by this attempt. Row reductions have not yet written any output.
                    if (sums == null && contributors > 0)
                    {
                        foreach (int previous in nodeIds)
                        {
                            if (previous == id) break;
                            if (!TryGetResultNodeId(previous, out _)) continue;
                            foreach (HistoryResultComponent component in components)
                                component.Entries[previous.ToString()].RemoveLastCycle(HarmonicSampleCount);
                        }
                    }
                    return false;
                }
                string name = sums == null ? id.ToString() : null;
                for (int i = 0; i < components.Count; i++)
                {
                    float[] curve = curves[i];
                    if (curve == null) continue;
                    if (sums == null) components[i].Entries[name].AddHarmonicCycle(curve);
                    else
                    {
                        double[] sum = sums[i];
                        for (int angle = 0; angle < HarmonicSampleCount; angle++) sum[angle] += curve[angle];
                    }
                }
                contributors++;
            }
            if (sums != null)
            {
                int divisor = reduction == HistoryResultFilterTypeEnum.Average ? contributors : 1;
                for (int i = 0; i < components.Count; i++)
                {
                    if (contributors == 0 || curves?[i] == null) continue;
                    HistoryResultEntries entry = components[i].Entries.GetValueByIndex(0);
                    entry.EnsureAdditionalCapacity(HarmonicSampleCount);
                    for (int angle = 0; angle < HarmonicSampleCount; angle++) entry.Add(angle, sums[i][angle] / divisor);
                }
            }
            return true;
        }
        private Func<int, int, float[][]> CreateStoredSampler(string name, string[] components, int step, int increment)
        {
            if (!TryGetStoredComplexFields(name, step, increment, out Field real, out Field imaginary, out var rotations) ||
                (rotations != null && rotations.Exists(HasFieldFilter))) return null;
            foreach (string component in components)
                if (!real.ContainsComponent(component)) return null;
            return CreateHarmonicSampler(real, imaginary, rotations, components, true);
        }
        // Leave spatial filters and unsupported source fields to the general field evaluation path.
        private Func<int, int, float[][]> CreateDerivedSampler(string name, string[] components, int step, int increment, int depth)
        {
            if (!_fieldIndex.ContainsKey((name.ToUpper(), step, increment))) return null;
            Func<int, int, float[][]> stored = CreateStoredSampler(name, components, step, increment);
            if (stored != null) return stored;
            if (depth >= _resultFieldOutputs.Count || !_resultFieldOutputs.TryGetValue(name, out ResultFieldOutput output) ||
                HasFieldFilter(output)) return null;
            if (output is ResultFieldOutputEquation equation)
            {
                if (components.Length != 1 || components[0] != ResultFieldOutputEquation.ComponentName) return null;
                return CreateEquationSampler(equation, step, increment, depth);
            }
            if (!(output is ResultFieldOutputLimit) && !(output is ResultFieldOutputEnvelope)) return null;
            //
            string[] names = output.GetComponentNames();
            float[][] values = new float[names.Length][];
            for (int i = 0; i < names.Length; i++) values[i] = new float[HarmonicSampleCount];
            float[][] curves = new float[components.Length][];
            for (int i = 0; i < components.Length; i++)
            {
                int position = Array.IndexOf(names, components[i]);
                if (position < 0) return null;
                curves[i] = values[position];
            }
            if (output is ResultFieldOutputLimit limit)
            {
                Func<int, int, float[][]> source = CreateDerivedSampler(limit.FieldName, new string[] { limit.ComponentName },
                                                                       step, increment, depth + 1);
                if (source == null || limit.ItemNameLimit.Values.Any(value => (float)value == 0)) return null;
                // Removing a part drops labels without renumbering the stored result rows.
                int length = 0;
                foreach (var entry in _nodeIdsLookUp) length = Math.Max(length, entry.Value + 1);
                float[] limits = GetNodalLimits(limit, length);
                return (id, index) =>
                {
                    float[] input = source(id, index)?[0];
                    if (input == null) return null;
                    for (int angle = 0; angle < HarmonicSampleCount; angle++)
                        ComputeLimit(input[angle], limits[index], out values[0][angle], out values[1][angle]);
                    return curves;
                };
            }
            //
            var envelope = (ResultFieldOutputEnvelope)output;
            var sources = new List<Func<int, int, float[][]>>();
            string[] selected = new string[] { envelope.ComponentName };
            foreach (var record in GetAllExistingIncrementIds())
            {
                foreach (int number in record.Value)
                {
                    if (!_fieldIndex.ContainsKey((envelope.FieldName.ToUpper(), record.Key, number))) continue;
                    // Sample only a stored pair or its rotations here. Nested envelopes would expand across all increments again.
                    Func<int, int, float[][]> source = CreateStoredSampler(envelope.FieldName, selected, record.Key, number);
                    if (source == null) return null;
                    sources.Add(source);
                }
            }
            if (sources.Count == 0) return null;
            List<float[]> samples = new List<float[]>(sources.Count);
            return (id, index) =>
            {
                samples.Clear();
                foreach (var source in sources)
                {
                    float[] input = source(id, index)?[0];
                    if (input == null) return null;
                    samples.Add(input);
                }
                ComputeEnvelope(samples, values[0], values[1], values[2]);
                return curves;
            };
        }
        // A field equation acts pointwise. Feed the same evaluator one node's cycle instead of one angle's mesh.
        private Func<int, int, float[][]> CreateEquationSampler(ResultFieldOutputEquation equation, int step, int increment,
                                                               int depth)
        {
            if (MyNCalc.ExistingParameters == null ||
                CheckResultFieldOutputEquation(equation.Equation, out _, out var references, true) != null) return null;
            CaeGlobals.OrderedDictionary<string, object> parameters = MyNCalc.ExistingParameters.DeepCopy();
            var sources = new List<(string[] Keys, Func<int, int, float[][]> Sample)>();
            foreach (var group in references.GroupBy(entry => entry.Value[0]))
            {
                string[] components = group.Select(entry => entry.Value[1]).ToArray();
                Func<int, int, float[][]> source = CreateDerivedSampler(group.Key, components, step, increment, depth + 1);
                if (source == null) return null;
                sources.Add((group.Select(entry => entry.Key).ToArray(), source));
            }
            var inputs = new Dictionary<string, float[]>();
            float[][] curves = new float[1][];
            return (id, index) =>
            {
                foreach (var source in sources)
                {
                    float[][] values = source.Sample(id, index);
                    if (values == null) return null;
                    for (int i = 0; i < values.Length; i++) inputs[source.Keys[i]] = values[i];
                }
                // Do not register the cycle arrays in the model's parameter table or in a parent equation.
                CaeGlobals.OrderedDictionary<string, object> previous = MyNCalc.ExistingParameters;
                try
                {
                    MyNCalc.ExistingParameters = parameters;
                    curves[0] = EvaluateFieldEquation(equation.Equation, inputs);
                    return curves;
                }
                catch
                {
                    // A missing model parameter or an undefined expression may affect only certain angles.
                    // Retry through the ordinary evaluator so it can omit precisely the unavailable fields.
                    return null;
                }
                finally
                {
                    MyNCalc.ExistingParameters = previous;
                }
            };
        }
        // Each sampler owns reusable buffers for one node. Consume the curves before sampling another node.
        private Func<int, int, float[][]> CreateHarmonicSampler(Field real, Field imaginary, List<ResultFieldOutput> transforms,
                                                                string[] components, bool multipleNodes)
        {
            CoordinateSystem[] axes = null;
            Dictionary<int, ShellResultElement[]> shellElements = null;
            int lastMaterial = -1;
            if (transforms != null)
            {
                axes = new CoordinateSystem[transforms.Count];
                int index = 0;
                foreach (ResultFieldOutput definition in transforms)
                {
                    if (definition is ResultFieldOutputCoordinateSystemTransform transform)
                    {
                        if (!_mesh.CoordinateSystems.TryGetValue(transform.CoordinateSystemName, out axes[index])) return null;
                    }
                    else if (definition is ResultFieldOutputMaterialAxes && HasShellResultData())
                    {
                        lastMaterial = index;
                        shellElements = _shellResultData.GetNodeElements(_mesh);
                    }
                    else return null;
                    index++;
                }
            }
            //
            // Evaluate a full cycle for each selected node without replacing the displayed field.
            bool invariant = false;
            bool rotate = false;
            string[] inputs = new string[components.Length];
            for (int i = 0; i < components.Length; i++)
            {
                inputs[i] = components[i];
                if (!real.ContainsComponent(inputs[i]) || real.IsComponentInvariant(inputs[i])) invariant = true;
                else if (axes != null) rotate = true;
            }
            if (rotate || shellElements != null)
            {
                if (!TryGetRotationComponents(real, out inputs) || (shellElements != null && inputs.Length != 6)) return null;
            }
            else if (invariant)
                inputs = real.GetComponentNames().Where(name => !real.IsComponentInvariant(name)).ToArray();
            float[][] realValues = new float[inputs.Length][];
            float[][] imaginaryValues = new float[inputs.Length][];
            float[][] samples = new float[inputs.Length][];
            Field cycle = invariant || rotate || shellElements != null ? new Field(real.Name) : null;
            float[][] curves = cycle == null ? samples : new float[components.Length][];
            for (int i = 0; i < inputs.Length; i++)
            {
                realValues[i] = real.GetComponentValues(inputs[i]);
                imaginaryValues[i] = imaginary.GetComponentValues(inputs[i]);
                if (realValues[i] == null || imaginaryValues[i] == null) return null;
                samples[i] = new float[HarmonicSampleCount];
                if (cycle != null) cycle.AddComponent(inputs[i], samples[i]);
            }
            //
            Action updateInvariants = null;
            bool first = true;
            return (id, index) =>
            {
                for (int i = 0; i < inputs.Length; i++)
                {
                    float r = realValues[i][index];
                    float im = imaginaryValues[i][index];
                    for (int angle = 0; angle < HarmonicSampleCount; angle++)
                        samples[i][angle] = HarmonicProjection.FromDegrees(angle).Evaluate(r, im);
                }
                double[] coor = null;
                if (axes != null && (rotate || lastMaterial >= 0))
                {
                    if (!_undeformedNodes.TryGetValue(id, out FeNode node)) return null;
                    coor = node.Coor;
                }
                // A material average changes invariants. Evaluate every rotation through the final
                // material average before taking invariants, then rotate just the direct components.
                for (int i = 0; i <= lastMaterial; i++)
                {
                    if (axes[i] != null) RotateHarmonicCycle(samples, axes[i], coor);
                    else
                    {
                        shellElements.TryGetValue(id, out ShellResultElement[] elements);
                        for (int angle = 0; angle < HarmonicSampleCount; angle++)
                            RotateMaterialTensor(samples, samples, angle, elements);
                    }
                }
                // Resolve the requested arrays once, then update them before rotating the components in place.
                if (cycle != null && first)
                {
                    first = false;
                    if (invariant) cycle.PrepareInvariants();
                    for (int i = 0; i < components.Length; i++) curves[i] = cycle.GetComponentValues(components[i]);
                    if (invariant && multipleNodes) updateInvariants = cycle.CreateHarmonicInvariantUpdate(samples);
                }
                else updateInvariants?.Invoke();
                if (rotate)
                {
                    for (int i = lastMaterial + 1; i < axes.Length; i++) RotateHarmonicCycle(samples, axes[i], coor);
                }
                return curves;
            };
        }
        private static void RotateHarmonicCycle(float[][] samples, CoordinateSystem axes, double[] coor)
        {
            Vec3D dx = axes.DirectionX(coor);
            Vec3D dy = axes.DirectionY(coor, dx);
            Vec3D dz = axes.DirectionZ(coor);
            Span<float> values = stackalloc float[samples.Length];
            for (int angle = 0; angle < samples[0].Length; angle++)
            {
                for (int i = 0; i < samples.Length; i++) values[i] = samples[i][angle];
                RotateComponents(values, dx, dy, dz);
                for (int i = 0; i < samples.Length; i++) samples[i][angle] = values[i];
            }
        }


        // Sampling by angle                                                                                                        
        private bool SampleHarmonicFields(Field real, Field imaginary, List<ResultFieldOutput> transforms,
                                         Dictionary<int, int> subset, string[] components, Action<Field, int> collect)
        {
            if (!TryGetRotationComponents(real, out string[] names)) return false;
            // Each filter extends the input region of the next. Resolve these dependencies in reverse,
            // then use the same compact positions for all operations in their original order.
            var filters = new (Action<float[], float[]> First, Action<float[], float[]> Second)[transforms.Count];
            for (int i = transforms.Count - 1; i >= 0; i--)
            {
                ResultFieldOutput transform = transforms[i];
                if (transform.Filter2.Type != FieldResultFilterTypeEnum.None)
                    filters[i].Second = CreateFieldFilter(transform.Filter2, subset);
                if (transform.Filter1.Type != FieldResultFilterTypeEnum.None)
                    filters[i].First = CreateFieldFilter(transform.Filter1, subset);
            }
            int length = subset == null ? real.GetComponentValues(names[0]).Length : subset.Count;
            Field instant = new Field(real.Name);
            float[][] inputs = new float[names.Length][];
            float[][] r = new float[names.Length][];
            float[][] im = new float[names.Length][];
            for (int i = 0; i < names.Length; i++)
            {
                float[] realValues = real.GetComponentValues(names[i]);
                float[] imaginaryValues = imaginary.GetComponentValues(names[i]);
                if (realValues == null || imaginaryValues == null) return false;
                if (subset == null)
                {
                    r[i] = realValues;
                    im[i] = imaginaryValues;
                }
                else
                {
                    r[i] = new float[length];
                    im[i] = new float[length];
                    foreach (var entry in subset)
                    {
                        r[i][entry.Value] = realValues[entry.Key];
                        im[i][entry.Value] = imaginaryValues[entry.Key];
                    }
                }
                inputs[i] = new float[length];
                instant.AddComponent(names[i], inputs[i]);
            }
            instant.PrepareInvariants();
            string[] all = instant.GetComponentNames();
            string[] required = transforms.Count == 1 ? components : all;
            foreach (string component in required) instant.GetComponentValues(component);
            Action update = instant.CreateHarmonicInvariantUpdate(inputs);
            //
            float[] scratch = new float[length];
            Action[] stages = new Action[transforms.Count];
            for (int i = 0; i < transforms.Count; i++)
            {
                string[] filtered = i == transforms.Count - 1 ? components : all;
                Action rotate = CreateCycleRotation(transforms[i], subset, inputs, update);
                if (rotate == null) return false;
                (Action<float[], float[]> First, Action<float[], float[]> Second) operations = filters[i];
                stages[i] = () =>
                {
                    rotate();
                    if (operations.First == null && operations.Second == null) return;
                    foreach (string component in filtered)
                    {
                        float[] values = instant.GetComponentValues(component);
                        if (values == null) continue;
                        if (operations.First != null) operations.First(values, scratch);
                        else operations.Second(values, scratch);
                        if (operations.First != null && operations.Second != null) operations.Second(scratch, values);
                        else Array.Copy(scratch, values, scratch.Length);
                    }
                };
            }
            for (int angle = 0; angle < HarmonicSampleCount; angle++)
            {
                for (int i = 0; i < names.Length; i++) EvaluateHarmonicComponent(r[i], im[i], angle, inputs[i]);
                update?.Invoke();
                foreach (Action stage in stages) stage();
                collect(instant, angle);
            }
            return true;
        }
        private Action CreateCycleRotation(ResultFieldOutput transform, Dictionary<int, int> subset, float[][] inputs,
                                           Action updateInvariants)
        {
            int length = inputs[0].Length;
            if (transform is ResultFieldOutputMaterialAxes || transform is ResultFieldOutputShellPlaneStress ||
                transform is ResultFieldOutputCompositeFailure)
            {
                if (!HasShellResultData() || inputs.Length != 6) return null;
                ShellResultElement[][] elements = new ShellResultElement[length][];
                foreach (var entry in _shellResultData.GetNodeElements(_mesh))
                {
                    if (!TryGetResultNodeId(entry.Key, out int index)) continue;
                    if (subset == null || subset.TryGetValue(index, out index)) elements[index] = entry.Value;
                }
                return () =>
                {
                    for (int i = 0; i < length; i++) RotateMaterialTensor(inputs, inputs, i, elements[i]);
                    updateInvariants?.Invoke();
                };
            }
            var rotation = (ResultFieldOutputCoordinateSystemTransform)transform;
            if (!_mesh.CoordinateSystems.TryGetValue(rotation.CoordinateSystemName, out CoordinateSystem axes)) return null;
            var basis = new (Vec3D X, Vec3D Y, Vec3D Z)[length];
            foreach (var entry in _undeformedNodes)
            {
                if (!TryGetResultNodeId(entry.Key, out int index)) continue;
                if (subset != null && !subset.TryGetValue(index, out index)) continue;
                double[] coor = entry.Value.Coor;
                Vec3D x = axes.DirectionX(coor);
                basis[index] = (x, axes.DirectionY(coor, x), axes.DirectionZ(coor));
            }
            return () =>
            {
                Span<float> values = stackalloc float[inputs.Length];
                for (int j = 0; j < length; j++)
                {
                    (Vec3D X, Vec3D Y, Vec3D Z) directions = basis[j];
                    if (directions.X == null) continue;
                    for (int i = 0; i < inputs.Length; i++) values[i] = inputs[i][j];
                    RotateComponents(values, directions.X, directions.Y, directions.Z);
                    for (int i = 0; i < inputs.Length; i++) inputs[i][j] = values[i];
                }
            };
        }
    }
}
