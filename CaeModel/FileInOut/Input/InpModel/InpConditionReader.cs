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
using System.IO;
using System.Linq;
using CaeGlobals;
using CaeMesh;
using CaeModel;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Follows the boundary conditions, loads and temperatures of a solver deck from step to step the way the solver does
    internal class InpConditionReader
    {
        // Variables                                                                                                                
        private const int MaxItemsFromOneKeyword = 50;
        private const string AutoCreatedName = "Auto_created";
        // The options read, by keyword
        private static readonly Dictionary<string, string[]> _readOptions = new Dictionary<string, string[]>
        {
            { "*BOUNDARY", new string[] { "OP", "AMPLITUDE", "FIXED", "LOAD CASE", "SUBMODEL", "STEP" } },
            { "*CLOAD", new string[] { "OP", "AMPLITUDE", "LOAD CASE" } },
            { "*DLOAD", new string[] { "OP", "AMPLITUDE", "LOAD CASE" } },
            { "*CFLUX", new string[] { "OP", "AMPLITUDE", "ADD" } },
            { "*DFLUX", new string[] { "OP", "AMPLITUDE" } },
            { "*FILM", new string[] { "OP", "AMPLITUDE", "FILM AMPLITUDE" } },
            { "*RADIATE", new string[] { "OP", "AMPLITUDE", "RADIATION AMPLITUDE", "CAVITY" } },
            { "*TEMPERATURE", new string[] { "OP", "AMPLITUDE", "FILE", "STEP" } }
        };
        // The options of the solver without a counterpart in the model, by keyword
        private static readonly Dictionary<string, string[]> _keptOptions = new Dictionary<string, string[]>
        {
            { "*BOUNDARY", new string[] { "USER", "MASS FLOW", "MASS FLOW RATE", "TIME DELAY", "DATA SET", "BASE MOTION" } },
            { "*CLOAD", new string[] { "USER", "SUBMODEL", "STEP", "DATA SET", "SECTOR", "OMEGA0", "TIME DELAY" } },
            { "*DLOAD", new string[] { "SUBMODEL", "STEP", "DATA SET", "SECTOR", "TIME DELAY" } },
            { "*CFLUX", new string[] { "USER", "TIME DELAY" } },
            { "*DFLUX", new string[] { "TIME DELAY" } },
            { "*FILM", new string[] { "TIME DELAY", "FILM TIME DELAY" } },
            { "*RADIATE", new string[] { "TIME DELAY", "RADIATION TIME DELAY", "ENVNODE" } },
            { "*TEMPERATURE", new string[] { "USER", "SUBMODEL", "DATA SET", "TIME DELAY", "BSTEP" } }
        };
        private readonly FeMesh _mesh;
        private readonly bool _twoD;
        private readonly bool _axisymmetric;
        private readonly string _folder;
        private readonly IDictionary<string, FeReferencePoint> _referencePoints;
        private readonly IDictionary<string, Amplitude> _amplitudes;
        private readonly Dictionary<string, HashSet<int>> _surfaceFaces;
        private readonly HashSet<string> _openedKeywords;
        private readonly HashSet<string> _clearedKeptKeywords;
        private readonly List<InpBoundaryData> _boundaries;
        private readonly List<InpLoadData> _loads;
        private readonly List<InpTemperatureData> _temperatures;
        private readonly List<InpKeptBlock> _keptBlocks;
        private readonly List<Step> _bodyFluxEndSteps;
        private Step _step;
        private double _totalTime;
        private bool _temperaturesGiven;
        private bool _temperaturesCleared;
        private bool _bodyFluxCleared;


        // Constructors                                                                                                             
        public InpConditionReader(FeMesh mesh, ModelSpaceEnum modelSpace, IDictionary<string, FeReferencePoint> referencePoints,
                                  IDictionary<string, Amplitude> amplitudes, string folder)
        {
            _mesh = mesh;
            _twoD = modelSpace.IsTwoD();
            _axisymmetric = modelSpace == ModelSpaceEnum.Axisymmetric;
            _referencePoints = referencePoints;
            _amplitudes = amplitudes;
            _folder = folder;
            _surfaceFaces = new Dictionary<string, HashSet<int>>();
            _openedKeywords = new HashSet<string>();
            _clearedKeptKeywords = new HashSet<string>();
            _boundaries = new List<InpBoundaryData>();
            _loads = new List<InpLoadData>();
            _temperatures = new List<InpTemperatureData>();
            _keptBlocks = new List<InpKeptBlock>();
            _bodyFluxEndSteps = new List<Step>();
        }


        // Methods                                                                                                                  
        public static bool IsConditionKeyword(string keyword)
        {
            return _readOptions.ContainsKey(keyword);
        }
        // A step without a type of its own in the model is given as null, it takes over everything
        public void BeginStep(Step step, bool perturbation)
        {
            _step = step;
            // The solver starts a perturbation step without the concentrated loads and the temperatures of the step before,
            // and a buckling or a steady state dynamics step without any loads
            bool isWithoutLoads = step is BuckleStep || step is SteadyStateDynamicsStep;
            if (perturbation || isWithoutLoads) Clear("*CLOAD");
            if (perturbation || step is BuckleStep) Clear("*TEMPERATURE");
            if (isWithoutLoads)
            {
                foreach (string keyword in new string[] { "*DLOAD", "*DFLUX", "*FILM", "*RADIATE" }) Clear(keyword);
            }
            //
            _openedKeywords.Clear();
            _clearedKeptKeywords.Clear();
            _temperaturesGiven = false;
            _temperaturesCleared = false;
            _bodyFluxCleared = false;
            foreach (var boundary in _boundaries) boundary.IsNew = false;
            foreach (var load in _loads) load.IsNew = false;
            foreach (var block in _keptBlocks) block.IsNew = false;
        }
        public void Read(string[] lines)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(lines[0]);
            string keyword = keywordLine.Keyword;
            //
            bool isFirst = _openedKeywords.Add(keyword);
            bool isNew = keywordLine.GetUpper("OP") == "NEW";
            if (isFirst && isNew) Clear(keyword);
            if (keyword == "*TEMPERATURE") _temperaturesGiven = true;
            //
            string[] dataLines = lines.Skip(1).ToArray();
            bool fromFile = keyword == "*TEMPERATURE" && keywordLine.Has("FILE");
            if (dataLines.Length == 0 && !fromFile) return;
            //
            if (isFirst && !isNew && _keptBlocks.Any(block => block.Keyword == keyword))
                InpFileReader.AddWarning("The data of a previous step kept as a user keyword might be replaced by: " + lines[0]);
            //
            List<string> keptLines = new List<string>();
            try
            {
                if (_keptOptions[keyword].Any(keywordLine.Has) || !AreAmplitudesKnown(keywordLine) ||
                    (keywordLine.Has("SUBMODEL") && keywordLine.GetInt("STEP") == null) ||
                    (fromFile && (keywordLine.GetInt("STEP") == null || dataLines.Length > 0)))
                    keptLines.AddRange(dataLines);
                else
                {
                    foreach (string option in keywordLine.GetOptionTextsExcept(_readOptions[keyword]))
                        InpFileReader.AddWarning("The option '" + option + "' was not imported: " + lines[0]);
                    //
                    if (keyword == "*BOUNDARY") ReadBoundary(keywordLine, dataLines, keptLines);
                    else if (keyword == "*CLOAD") ReadCLoad(keywordLine, dataLines, keptLines);
                    else if (keyword == "*DLOAD") ReadDLoad(keywordLine, dataLines, keptLines);
                    else if (keyword == "*CFLUX") ReadCFlux(keywordLine, dataLines, keptLines);
                    else if (keyword == "*TEMPERATURE") ReadTemperature(keywordLine, dataLines, keptLines);
                    else ReadSurfaceFlux(keywordLine, dataLines, keptLines);
                    //
                    if (keptLines.Count == 0) return;
                }
            }
            catch (Exception ex)
            {
                InpFileReader.AddWarning("The data was kept as a user keyword, because it could not be read (" + ex.Message +
                                         "): " + lines[0]);
                keptLines = new List<string>(dataLines);
            }
            // Only the data that did not find its place in the model stays a user keyword
            if (!isNew && HasPreviousItems(keyword))
                InpFileReader.AddWarning("The data kept as a user keyword might replace the data of a previous step: " + lines[0]);
            keptLines.Insert(0, keywordLine.GetLineWithout("OP"));
            _keptBlocks.Add(new InpKeptBlock(keyword, string.Join(Environment.NewLine, keptLines)));
        }
        public void EndStep(Step step, List<CalculixUserKeyword> userKeywords)
        {
            CheckReachedValues(step);
            foreach (var boundary in _boundaries)
            {
                BoundaryCondition boundaryCondition = boundary.Create(_twoD, step is SteadyStateDynamicsStep);
                step.AddBoundaryCondition(boundaryCondition);
            }
            foreach (var load in _loads)
            {
                if (step.IsLoadTypeSupported(load.Type))
                    step.AddLoad(load.Create(_twoD, _axisymmetric, step is SteadyStateDynamicsStep));
            }
            // A step without temperatures keeps the ones of the step before also in the deck written from the model
            if (_temperaturesGiven)
            {
                foreach (var temperature in _temperatures) step.AddDefinedField(temperature.Create());
                if (_temperaturesCleared && step.DefinedFields.Count == 0)
                    AddUserKeyword("*Temperature, op=New", step, userKeywords);
            }
            if (_bodyFluxCleared && !_clearedKeptKeywords.Contains("*DFLUX")) _bodyFluxEndSteps.Add(step);
            foreach (string keyword in _clearedKeptKeywords)
            {
                if (keyword == "*DFLUX" || keyword == "*FILM" || keyword == "*RADIATE")
                    AddUserKeyword("*" + keyword[1] + keyword.Substring(2).ToLower() + ", op=New", step, userKeywords);
                else if (keyword == "*BOUNDARY")
                    InpFileReader.AddWarning("The boundary conditions kept as a user keyword in a previous step end at the step '" +
                                             step.Name + "', check the written file.");
            }
            foreach (var block in _keptBlocks)
            {
                if (block.IsNew || IsKeptBlockRepeated(block.Keyword, step)) AddUserKeyword(block.Text, step, userKeywords);
            }
            // The solver does not solve the other steps in time and keeps the values of the step before
            double timePeriod = step is StaticStep staticStep ? staticStep.TimePeriod : 0;
            HoldReachedValues(timePeriod, step is StaticStep && !(step is ModalDynamicsStep),
                              step is BuckleStep && step.Perturbation);
        }
        // A step kept as a user keyword, its time period is NaN when it is not known
        public void EndKeptStep(double timePeriod)
        {
            HoldReachedValues(timePeriod, true, false);
        }
        private void CheckReachedValues(Step step)
        {
            foreach (InpConditionData condition in _boundaries.Concat<InpConditionData>(_loads))
            {
                if (!condition.IsReachedUnknown || condition.IsNew ||
                    (condition is InpLoadData load && !step.IsLoadTypeSupported(load.Type))) continue;
                condition.IsReachedUnknown = false;
                InpFileReader.AddWarning("The solver keeps the value '" + condition.Name + "' has at the end of the previous " +
                                         "step also in the step '" + step.Name + "'. The value could not be computed, so its " +
                                         "amplitude starts again.");
            }
            foreach (var block in _keptBlocks)
            {
                InpKeywordLine keywordLine = new InpKeywordLine(block.Text.Split('\n')[0]);
                if (block.IsNew || block.Keyword == "*TEMPERATURE" || !IsKeptBlockRepeated(block.Keyword, step) ||
                    !new string[] { "AMPLITUDE", "FILM AMPLITUDE", "RADIATION AMPLITUDE" }.Any(
                        option => IsStepTimeAmplitude(keywordLine.Get(option)))) continue;
                InpFileReader.AddWarning("The solver keeps the values of the end of the previous step also in the step '" +
                                         step.Name + "', but the amplitude of the kept user keyword starts again: " +
                                         keywordLine.Line);
            }
        }
        // The solver applies an amplitude in step time only in its own step. The next steps keep the value reached at its end.
        private void HoldReachedValues(double timePeriod, bool isSolvedInTime, bool isWithoutHold)
        {
            _totalTime += timePeriod;
            foreach (var boundary in _boundaries.ToArray())
            {
                if (boundary.Type == typeof(SubmodelBC)) continue;
                double[] values = boundary.Type == typeof(TemperatureBC) ? new double[] { boundary.Temperature } : boundary.Values;
                bool isUnknown = false;
                for (int i = 0; i < values.Length; i++)
                {
                    if (double.IsNaN(values[i]) || double.IsInfinity(values[i])) continue;
                    if (isSolvedInTime) boundary.Reached[i] = values[i] * GetEndFactor(boundary.AmplitudeName, timePeriod);
                    if (double.IsNaN(boundary.Reached[i]) || boundary.PhaseDeg != 0) isUnknown = true;
                }
                if (isWithoutHold || !IsStepTimeAmplitude(boundary.AmplitudeName)) continue;
                if (isUnknown) boundary.IsReachedUnknown = true;
                else
                {
                    for (int i = 0; i < values.Length; i++)
                    {
                        if (!double.IsNaN(values[i]) && !double.IsInfinity(values[i])) values[i] = boundary.Reached[i];
                    }
                    if (boundary.Type == typeof(TemperatureBC)) boundary.Temperature = values[0];
                    boundary.AmplitudeName = null;
                }
            }
            foreach (var load in _loads.ToArray())
            {
                bool isHeld = false;
                bool isUnknown = false;
                double[] values = load.Values.ToArray();
                for (int i = 0; i < values.Length; i++)
                {
                    // The film coefficient and the emissivity have an amplitude of their own
                    bool isSecond = i == 1 && (load.Type == typeof(FilmHeatTransfer) || load.Type == typeof(RadiationHeatTransfer));
                    string amplitudeName = isSecond ? load.SecondAmplitudeName : load.AmplitudeName;
                    if (isSolvedInTime) load.Reached[i] = values[i] * GetEndFactor(amplitudeName, timePeriod);
                    if (isWithoutHold || !IsStepTimeAmplitude(amplitudeName)) continue;
                    isHeld = true;
                    values[i] = load.Reached[i];
                    if (double.IsNaN(values[i]) || load.PhaseDeg != 0) isUnknown = true;
                }
                if (!isHeld) continue;
                if (isUnknown || (load.Type == typeof(CentrifLoad) && values[0] < 0))
                {
                    load.IsReachedUnknown = true;
                    continue;
                }
                load.Values = values;
                if (IsStepTimeAmplitude(load.AmplitudeName)) load.AmplitudeName = null;
                if (IsStepTimeAmplitude(load.SecondAmplitudeName)) load.SecondAmplitudeName = null;
                if (values.All(value => value == 0) && load.Type != typeof(FilmHeatTransfer) &&
                    load.Type != typeof(RadiationHeatTransfer)) _loads.Remove(load);
            }
        }
        private bool IsStepTimeAmplitude(string name)
        {
            return name != null && _amplitudes.TryGetValue(name, out Amplitude amplitude) &&
                   amplitude.TimeSpan == AmplitudeTimeSpanEnum.StepTime;
        }
        private double GetEndFactor(string amplitudeName, double timePeriod)
        {
            if (amplitudeName == null) return 1;
            Amplitude amplitude;
            if (!_amplitudes.TryGetValue(amplitudeName, out amplitude) || amplitude.TimeAmplitude.Length == 0) return double.NaN;
            //
            double time = amplitude.TimeSpan == AmplitudeTimeSpanEnum.TotalTime ? _totalTime : timePeriod;
            if (double.IsNaN(time)) return double.NaN;
            // Outside of its points the amplitude is constant
            time -= amplitude.ShiftX;
            double[][] points = amplitude.TimeAmplitude;
            int last = Array.FindLastIndex(points, point => point[0] <= time);
            double value;
            if (last < 0) value = points[0][1];
            else if (last == points.Length - 1) value = points[last][1];
            else
            {
                double ratio = (time - points[last][0]) / (points[last + 1][0] - points[last][0]);
                value = points[last][1] + ratio * (points[last + 1][1] - points[last][1]);
            }
            return value + amplitude.ShiftY;
        }
        public void EndBodyFluxes(IEnumerable<Step> steps, List<CalculixUserKeyword> userKeywords)
        {
            // The end of the body fluxes is written only in a model with surface fluxes
            if (steps.Any(step => step.Loads.Values.Any(load => load is DFlux))) return;
            foreach (Step step in _bodyFluxEndSteps)
            {
                if (step.Loads.Values.Any(load => load is BodyFlux))
                    InpFileReader.AddWarning("The body fluxes of a previous step end at the step '" + step.Name +
                                             "', check the written file.");
                else AddUserKeyword("*Dflux, op=New", step, userKeywords);
            }
        }
        private static void AddUserKeyword(string text, Step step, List<CalculixUserKeyword> userKeywords)
        {
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(text);
            userKeyword.Parent = step;
            userKeywords.Add(userKeyword);
        }
        private static bool IsKeptBlockRepeated(string keyword, Step step)
        {
            if (keyword == "*BOUNDARY") return !(step is ModalDynamicsStep);
            else if (keyword == "*CLOAD") return step.IsLoadTypeSupported(typeof(CLoad));
            else if (keyword == "*DLOAD") return step.IsLoadTypeSupported(typeof(DLoad));
            else if (keyword == "*CFLUX") return step.IsLoadTypeSupported(typeof(CFlux));
            else if (keyword == "*TEMPERATURE") return step.DefinedFields.Count > 0;
            else return step.IsLoadTypeSupported(typeof(DFlux));
        }
        private bool HasPreviousItems(string keyword)
        {
            if (keyword == "*BOUNDARY") return _boundaries.Any(boundary => !boundary.IsNew);
            else if (keyword == "*TEMPERATURE") return false;
            else return _loads.Any(load => !load.IsNew && load.Keyword == keyword);
        }
        private void Clear(string keyword)
        {
            if (keyword == "*BOUNDARY") _boundaries.Clear();
            else if (keyword == "*TEMPERATURE")
            {
                _temperatures.Clear();
                _temperaturesCleared = true;
            }
            // The solver keeps the fluxes together with the concentrated loads and clears them at once
            else
            {
                if (keyword == "*DFLUX") _bodyFluxCleared = _loads.Any(load => load.Type == typeof(BodyFlux));
                _loads.RemoveAll(load => load.Keyword == keyword || (keyword == "*CLOAD" && load.Keyword == "*CFLUX"));
            }
            //
            int count = _keptBlocks.RemoveAll(block => block.Keyword == keyword ||
                                                       (keyword == "*CLOAD" && block.Keyword == "*CFLUX"));
            if (count > 0) _clearedKeptKeywords.Add(keyword);
        }
        private bool AreAmplitudesKnown(InpKeywordLine keywordLine)
        {
            return new string[] { "AMPLITUDE", "FILM AMPLITUDE", "RADIATION AMPLITUDE" }.All(
                   option => !keywordLine.Has(option) || _amplitudes.ContainsKey(keywordLine.Get(option) ?? ""));
        }
        private static double GetValue(string[] fields, int index)
        {
            return fields.Length > index && fields[index].Length > 0 ? InpKeywordLine.ParseDouble(fields[index]) : 0;
        }
        // Boundary conditions
        private void ReadBoundary(InpKeywordLine keywordLine, string[] lines, List<string> keptLines)
        {
            // *Boundary, Amplitude=Amp-1
            // Set_1, 2, 2
            // Set_1, 3, 3, 0.001
            // Set_1, 1, 6, 0
            // 125, 11, 11, 50
            bool isFixed = keywordLine.Has("FIXED");
            bool isSubmodel = keywordLine.Has("SUBMODEL");
            int? loadCase = keywordLine.GetInt("LOAD CASE");
            string amplitude = keywordLine.Get("AMPLITUDE");
            List<InpBoundaryData> boundaries = new List<InpBoundaryData>();
            Dictionary<string, InpBoundaryData> keyBoundary = new Dictionary<string, InpBoundaryData>();
            //
            foreach (string line in lines)
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                int first;
                int last;
                if (fields[1].ToUpper() == "ENCASTRE") // Abaqus
                {
                    first = 1;
                    last = 6;
                }
                else
                {
                    first = int.Parse(fields[1]);
                    last = fields.Length > 2 && fields[2].Length > 0 ? int.Parse(fields[2]) : first;
                }
                double value = GetValue(fields, 3);
                if (isFixed) value = double.PositiveInfinity;
                //
                bool isTemperature = first == 11 && last == 11;
                InpNodeRegion region = GetNodeRegion(fields[0], !isTemperature && !isSubmodel);
                Type type = isTemperature ? typeof(TemperatureBC) :
                            isSubmodel ? typeof(SubmodelBC) : typeof(DisplacementRotation);
                int[] dofs = isTemperature ? new int[0] : GetBoundaryDofs(first, last, value, region);
                //
                if (region == null || dofs == null || !IsBoundarySupported(type) ||
                    (isTemperature && (isFixed || isSubmodel || loadCase != null)) ||
                    (isFixed && (isSubmodel || loadCase == 2)))
                {
                    keptLines.Add(line);
                    continue;
                }
                //
                InpBoundaryData boundary;
                string key = type.Name + "|" + region.Key;
                if (!keyBoundary.TryGetValue(key, out boundary))
                {
                    boundary = new InpBoundaryData(type, region);
                    boundary.AmplitudeName = amplitude;
                    if (isSubmodel) boundary.StepNumber = keywordLine.GetInt("STEP").Value;
                    boundaries.Add(boundary);
                    keyBoundary.Add(key, boundary);
                }
                boundary.Lines.Add(line);
                boundary.Ranges.Add((region.IsRotation ? "R" : "") + first + "-" + last);
                if (isTemperature) boundary.Temperature = value;
                else foreach (int dof in dofs) boundary.Values[dof - 1] = value;
            }
            //
            if (!isFixed && !isSubmodel && loadCase == null && amplitude == null)
            {
                foreach (var boundary in boundaries) boundary.DetectFixed(_twoD);
            }
            boundaries = JoinNodes(boundaries, boundary => boundary.Region, boundary => boundary.Signature);
            if (boundaries.Count > MaxItemsFromOneKeyword)
            {
                foreach (var boundary in boundaries) keptLines.AddRange(boundary.Lines);
                return;
            }
            //
            foreach (var boundary in boundaries)
            {
                SetNodeRegionName(boundary.Region);
                if (loadCase == 2) AddImaginaryBoundary(boundary);
                else AddBoundary(boundary);
            }
        }
        private int[] GetBoundaryDofs(int first, int last, double value, InpNodeRegion region)
        {
            if (first < 1 || last > 6 || last < first || region == null) return null;
            //
            List<int> dofs = new List<int>();
            for (int i = first; i <= last; i++)
            {
                int dof = i;
                if (region.IsRotation)
                {
                    if (i > 3) return null;
                    dof = i + 3;
                }
                // The elements of a 2D model do not have the other degrees of freedom
                if (_twoD && dof >= 3 && dof <= 5)
                {
                    if (value != 0) return null;
                }
                else dofs.Add(dof);
            }
            return dofs.Count == 0 ? null : dofs.ToArray();
        }
        private bool IsBoundarySupported(Type type)
        {
            if (_step == null) return true;
            //
            BoundaryCondition boundaryCondition;
            if (type == typeof(TemperatureBC))
                boundaryCondition = new TemperatureBC("BC", "Region", RegionTypeEnum.NodeSetName, 0, _twoD);
            else if (type == typeof(SubmodelBC))
                boundaryCondition = new SubmodelBC("BC", "Region", RegionTypeEnum.NodeSetName, _twoD);
            else boundaryCondition = new FixedBC("BC", "Region", RegionTypeEnum.NodeSetName, _twoD);
            return _step.IsBoundaryConditionSupported(boundaryCondition);
        }
        private void AddBoundary(InpBoundaryData boundary)
        {
            // The last value of a degree of freedom applies, so a covered one is removed
            string name = null;
            HashSet<int> nodeIds = new HashSet<int>(boundary.Region.NodeIds);
            foreach (var previous in _boundaries.ToArray())
            {
                if ((previous.Type == typeof(TemperatureBC)) != (boundary.Type == typeof(TemperatureBC)) ||
                    !previous.Region.NodeIds.Overlaps(nodeIds)) continue;
                //
                bool isCovered = previous.Region.NodeIds.All(nodeIds.Contains);
                boundary.SetReached(previous, isCovered && previous.Region.NodeIds.Count == nodeIds.Count);
                if (!isCovered) continue;
                //
                if (previous.RemoveValues(boundary))
                {
                    _boundaries.Remove(previous);
                    if (name == null && previous.GetBaseName() == boundary.GetBaseName()) name = previous.Name;
                }
            }
            HashSet<string> names = new HashSet<string>(_boundaries.Select(item => item.Name), StringComparer.OrdinalIgnoreCase);
            boundary.Name = name ?? names.GetNextNumberedKey(boundary.GetBaseName());
            boundary.IsNew = true;
            _boundaries.Add(boundary);
        }
        private void AddImaginaryBoundary(InpBoundaryData boundary)
        {
            double[] imaginary = boundary.Values;
            double[] real = new double[imaginary.Length];
            // The real part of the same degrees of freedom was given before
            for (int i = 0; i < imaginary.Length; i++)
            {
                if (double.IsNaN(imaginary[i])) continue;
                foreach (var item in _boundaries.ToArray())
                {
                    if (!item.IsNew || item.PhaseDeg != 0 || item.Type != typeof(DisplacementRotation) ||
                        double.IsNaN(item.Values[i]) || item.Region.Key != boundary.Region.Key || item.AmplitudeName != boundary.AmplitudeName) continue;
                    //
                    real[i] = item.Values[i];
                    item.Values[i] = double.NaN;
                    if (item.Values.All(double.IsNaN)) _boundaries.Remove(item);
                }
            }
            //
            while (imaginary.Any(value => !double.IsNaN(value)))
            {
                double phaseDeg;
                double[] values;
                bool[] used;
                InpComplexValues.Combine(real, imaginary, out values, out phaseDeg, out used);
                InpBoundaryData complexBoundary = new InpBoundaryData(boundary.Type, boundary.Region);
                complexBoundary.AmplitudeName = boundary.AmplitudeName;
                complexBoundary.PhaseDeg = phaseDeg;
                for (int i = 0; i < imaginary.Length; i++)
                {
                    if (!used[i]) continue;
                    complexBoundary.Values[i] = values[i];
                    imaginary[i] = double.NaN;
                }
                AddBoundary(complexBoundary);
            }
        }
        // Loads
        private void ReadCLoad(InpKeywordLine keywordLine, string[] lines, List<string> keptLines)
        {
            // *CLoad, Amplitude=Amp-1
            // LD_BRTIP, 2, 10000 - Concentrated force (f1,f2,f3)
            // 6623, 1, 22.99137  - Concentrated force (f1,f2,f3)
            // LD_BRTIP, 6, 10000 - Moment (m1,m2,m3)
            List<InpLoadData> loads = new List<InpLoadData>();
            Dictionary<string, InpLoadData> keyLoad = new Dictionary<string, InpLoadData>();
            foreach (string line in lines)
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                int dof = int.Parse(fields[1]);
                double value = GetValue(fields, 2);
                InpNodeRegion region = GetNodeRegion(fields[0], true);
                if (region != null && region.IsRotation) dof = dof <= 3 ? dof + 3 : 0;
                Type type = dof > 3 ? typeof(MomentLoad) : typeof(CLoad);
                //
                if (region == null || dof < 1 || dof > 6 || (_twoD && dof >= 3 && dof <= 5) || !IsLoadSupported(type))
                {
                    keptLines.Add(line);
                    continue;
                }
                //
                int component = (dof - 1) % 3;
                InpLoadData load;
                string key = type.Name + "|" + region.Key;
                // A repeated component is a load of its own, because the solver adds it
                if (!keyLoad.TryGetValue(key, out load) || load.IsGiven[component])
                {
                    load = new InpLoadData("*CLOAD", type, 3);
                    load.NodeRegion = region;
                    load.IsGiven = new bool[3];
                    loads.Add(load);
                    keyLoad[key] = load;
                }
                load.Lines.Add(line);
                load.IsGiven[component] = true;
                load.Values[component] = value;
            }
            AddNodeLoads(keywordLine, loads, keptLines);
        }
        private void ReadCFlux(InpKeywordLine keywordLine, string[] lines, List<string> keptLines)
        {
            // *CFlux, Amplitude=Amp-1, Add
            // Set_1, 11, 100
            List<InpLoadData> loads = new List<InpLoadData>();
            foreach (string line in lines)
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                int dof = int.Parse(fields[1]);
                InpNodeRegion region = GetNodeRegion(fields[0], false);
                if (region == null || (dof != 0 && dof != 11) || !IsLoadSupported(typeof(CFlux)))
                {
                    keptLines.Add(line);
                    continue;
                }
                InpLoadData load = new InpLoadData("*CFLUX", typeof(CFlux), 1);
                load.NodeRegion = region;
                load.Lines.Add(line);
                load.AddFlux = keywordLine.IsOn("ADD");
                load.Values[0] = GetValue(fields, 2);
                loads.Add(load);
            }
            AddNodeLoads(keywordLine, loads, keptLines);
        }
        private void AddNodeLoads(InpKeywordLine keywordLine, List<InpLoadData> loads, List<string> keptLines)
        {
            loads = JoinNodes(loads, load => load.NodeRegion, load => load.Signature);
            if (loads.Count > MaxItemsFromOneKeyword)
            {
                foreach (var load in loads) keptLines.AddRange(load.Lines);
                return;
            }
            foreach (var load in loads)
            {
                SetNodeRegionName(load.NodeRegion);
                load.RegionName = load.NodeRegion.Name;
                load.RegionType = load.NodeRegion.Type;
                load.Ids = load.NodeRegion.NodeIds.ToArray();
                AddLoad(load, keywordLine);
            }
        }
        private void ReadDLoad(InpKeywordLine keywordLine, string[] lines, List<string> keptLines)
        {
            // *DLoad, Amplitude=Amp-1
            // Set_S3, P3, 1
            // Set_S4, EDNOR2, 1
            // Eall, GRAV, 9.81, 0, 0, -1
            // Eall, CENTRIF, 100, 0, 0, 0, 0, 0, 1
            // Eall, BX, 10
            List<InpLoadData> loads = new List<InpLoadData>();
            Dictionary<string, InpLoadData> keyLoad = new Dictionary<string, InpLoadData>();
            foreach (string line in lines)
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                string label = InpKeywordLine.Normalize(fields[1]);
                InpLoadData load = null;
                if (label == "GRAV" || label == "CENTRIF") load = GetPartBodyLoad(fields, label);
                else if (label == "BX" || label == "BY" || label == "BZ")
                {
                    int component = label[1] - 'X';
                    load = GetElementLoad(fields[0], "*DLOAD", typeof(BodyForce), 3);
                    if (load != null && (!_twoD || component < 2) && IsLoadSupported(load.Type))
                    {
                        double value = GetValue(fields, 2);
                        InpLoadData existing;
                        if (keyLoad.TryGetValue(load.RegionName, out existing) && !existing.IsGiven[component]) load = existing;
                        else
                        {
                            existing = null;
                            load.IsGiven = new bool[3];
                            keyLoad[load.RegionName] = load;
                        }
                        load.IsGiven[component] = true;
                        load.Values[component] = value;
                        load.Lines.Add(line);
                        if (existing != null) continue;
                    }
                    else load = null;
                }
                else if (label.StartsWith("EDNOR") || label.StartsWith("P"))
                {
                    if (AddFaceLoads(loads, keyLoad, fields[0], label, new double[] { GetValue(fields, 2) }, "*DLOAD",
                                     label[0] == 'P' ? typeof(DLoad) : typeof(ShellEdgeLoad), line)) continue;
                }
                //
                // The solver cannot take the zero gravity that is written as the real part of an imaginary one
                if (load != null && label == "GRAV" && keywordLine.GetInt("LOAD CASE") == 2)
                {
                    load.AmplitudeName = keywordLine.Get("AMPLITUDE");
                    if (GetRealLoad(load) == null) load = null;
                }
                //
                if (load == null) keptLines.Add(line);
                else
                {
                    if (load.Lines.Count == 0) load.Lines.Add(line);
                    loads.Add(load);
                }
            }
            AddElementLoads(keywordLine, loads, keptLines);
        }
        private InpLoadData GetPartBodyLoad(string[] fields, string label)
        {
            Type type = label == "GRAV" ? typeof(GravityLoad) : typeof(CentrifLoad);
            InpLoadData load = GetElementLoad(fields[0], "*DLOAD", type, label == "GRAV" ? 3 : 1);
            if (load == null || load.IsSingleElement || !IsLoadSupported(type)) return null;
            //
            double[] values = new double[7];
            for (int i = 0; i < values.Length; i++) values[i] = GetValue(fields, i + 2);
            Vec3D direction = label == "GRAV" ? new Vec3D(values[1], values[2], values[3]) :
                                                new Vec3D(values[4], values[5], values[6]);
            double length = direction.Len;
            if (label == "GRAV")
            {
                if (length == 0 && values[0] != 0) return null;
                if (_twoD && direction.Z != 0) return null;
                if (length > 0) direction = direction * (values[0] / length);
                load.Values = new double[] { direction.X, direction.Y, direction.Z };
            }
            else
            {
                if (length == 0 || values[0] < 0) return null;
                load.Values[0] = values[0];
                load.Axis = values.Skip(1).ToArray();
            }
            return load;
        }
        private void ReadSurfaceFlux(InpKeywordLine keywordLine, string[] lines, List<string> keptLines)
        {
            // *DFlux, Amplitude=Amp-1
            // Surface-1, S, 10
            // Set_1, BF, 10
            // *Film, Amplitude=Amp-1, Film amplitude=Amp-2
            // Set_S3, F3, 20, 0.5
            // *Radiate, Amplitude=Amp-1, Radiation amplitude=Amp-2, Cavity=C1
            // Set_S3, R3CR, 20, 0.5
            string keyword = keywordLine.Keyword;
            Type type = keyword == "*DFLUX" ? typeof(DFlux) : keyword == "*FILM" ? typeof(FilmHeatTransfer) :
                                                                                   typeof(RadiationHeatTransfer);
            List<InpLoadData> loads = new List<InpLoadData>();
            Dictionary<string, InpLoadData> keyLoad = new Dictionary<string, InpLoadData>();
            foreach (string line in lines)
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                string label = InpKeywordLine.Normalize(fields[1]);
                double[] values = new double[type == typeof(DFlux) ? 1 : 2];
                //
                if (label == "BF" && type == typeof(DFlux))
                {
                    InpLoadData load = GetElementLoad(fields[0], keyword, typeof(BodyFlux), 1);
                    if (load != null && IsLoadSupported(load.Type))
                    {
                        load.Values[0] = GetValue(fields, 2);
                        load.Lines.Add(line);
                        loads.Add(load);
                    }
                    else keptLines.Add(line);
                    continue;
                }
                bool isCavity = type == typeof(RadiationHeatTransfer) && label.EndsWith("CR");
                if (isCavity) label = label.Substring(0, label.Length - 2);
                if (label[0] != keyword[1] && !(type == typeof(DFlux) && label[0] == 'S')) keptLines.Add(line);
                else
                {
                    if (!label.EndsWith("NU") && !label.EndsWith("FC"))
                    {
                        for (int i = 0; i < values.Length; i++) values[i] = GetValue(fields, i + 2);
                    }
                    if (!AddFaceLoads(loads, keyLoad, fields[0], label, values, keyword, type, line, isCavity)) keptLines.Add(line);
                }
            }
            AddElementLoads(keywordLine, loads, keptLines);
        }
        private void AddElementLoads(InpKeywordLine keywordLine, List<InpLoadData> loads, List<string> keptLines)
        {
            if (loads.Count > MaxItemsFromOneKeyword)
            {
                foreach (var load in loads) keptLines.AddRange(load.Lines.Distinct());
                return;
            }
            foreach (var load in loads)
            {
                if (load.IsFaceLoad)
                {
                    load.Ids = load.Faces.ToArray();
                    load.RegionName = GetSurfaceName(load.Ids);
                    load.RegionType = RegionTypeEnum.SurfaceName;
                }
                else if (load.IsSingleElement) load.RegionName = GetElementSetName(load.Ids);
            }
            foreach (var load in loads) AddLoad(load, keywordLine);
        }
        private bool IsLoadSupported(Type type)
        {
            return _step == null || _step.IsLoadTypeSupported(type);
        }
        private InpLoadData GetElementLoad(string regionName, string keyword, Type type, int numOfValues)
        {
            int elementId;
            FeElementSet elementSet;
            BasePart part;
            InpLoadData load = new InpLoadData(keyword, type, numOfValues);
            load.RegionType = RegionTypeEnum.ElementSetName;
            if (int.TryParse(regionName, out elementId))
            {
                if (!_mesh.Elements.ContainsKey(elementId)) return null;
                load.RegionName = regionName;
                load.IsSingleElement = true;
                load.Ids = new int[] { elementId };
            }
            else if (_mesh.ElementSets.TryGetValue(regionName, out elementSet))
            {
                load.RegionName = elementSet.Name;
                load.Ids = elementSet.Labels;
            }
            else if (_mesh.Parts.TryGetValue(regionName, out part))
            {
                load.RegionName = part.Name;
                load.RegionType = RegionTypeEnum.PartName;
                load.Ids = part.Labels;
            }
            else return null;
            return load;
        }
        // A face is stored as 10 * element id + the number of the face name
        private bool AddFaceLoads(List<InpLoadData> loads, Dictionary<string, InpLoadData> keyLoad, string regionName,
                                  string label, double[] values, string keyword, Type type, string line, bool isCavity = false)
        {
            if (!IsLoadSupported(type)) return false;
            //
            List<int> faces = new List<int>();
            FeSurface surface;
            InpLoadData region = GetElementLoad(regionName, keyword, type, 1);
            if (region == null)
            {
                if (label.Length > 1 || !_mesh.Surfaces.TryGetValue(regionName, out surface) || !surface.Valid ||
                    surface.Type != FeSurfaceType.Element) return false;
                faces.AddRange(GetSurfaceFaces(surface));
                if (_twoD && faces.Any(face => face % 10 <= 2)) return false;
            }
            else
            {
                foreach (int elementId in region.Ids)
                {
                    int face = GetFaceNumber(_mesh.Elements[elementId], label, type);
                    if (face == 0) return false;
                    faces.Add(10 * elementId + face);
                }
            }
            // The faces of equal kind and value form one surface; a repeated face is a load of its own
            Dictionary<string, List<int>> kindFaces = new Dictionary<string, List<int>>();
            foreach (int face in faces)
            {
                int number = face % 10;
                bool isShell = _mesh.Elements[face / 10] is FeElement2D;
                bool isOpposite = type == typeof(DLoad) && isShell && !_twoD && number == 2;
                string kind = !isShell ? "Solid" : number > 2 ? "Edge" : isOpposite ? "Opposite" : "Shell";
                if (kindFaces.TryGetValue(kind, out List<int> list)) list.Add(face);
                else kindFaces.Add(kind, new List<int>() { face });
            }
            foreach (var entry in kindFaces)
            {
                double[] faceValues = values.ToArray();
                string kind = entry.Key;
                if (kind == "Opposite")
                {
                    faceValues[0] *= -1;
                    kind = "Shell";
                }
                InpLoadData load;
                string key = type.Name + "|" + kind + "|" + isCavity + "|" + string.Join("|", faceValues);
                if (!keyLoad.TryGetValue(key, out load) || entry.Value.Any(load.Faces.Contains))
                {
                    load = new InpLoadData(keyword, type, values.Length);
                    load.Values = faceValues;
                    load.FaceKind = kind;
                    load.IsCavity = isCavity;
                    load.Faces = new HashSet<int>();
                    loads.Add(load);
                    keyLoad[key] = load;
                }
                load.Faces.UnionWith(entry.Value);
                load.Lines.Add(line);
            }
            return true;
        }
        private int GetFaceNumber(FeElement element, string label, Type type)
        {
            int number;
            bool isShell = element is FeElement2D;
            if (!isShell && !(element is FeElement3D)) return 0;
            //
            if (type == typeof(ShellEdgeLoad))
            {
                if (_twoD || !isShell || label.Length != 6 || !int.TryParse(label.Substring(5), out number)) return 0;
                return number >= 1 && number <= 4 ? number + 2 : 0;
            }
            //
            string side = label.Substring(1);
            if (type == typeof(DLoad))
            {
                if (side == "" && isShell && !_twoD) return 1;
                if (!int.TryParse(side, out number) || side.Length != 1) return 0;
                if (_twoD) return number >= 1 && number <= 4 ? number + 2 : 0;
                if (isShell) return number == 1 || number == 2 ? number : 0;
                return number >= 1 && number <= 6 ? number : 0;
            }
            //
            if (_twoD)
            {
                // The model has no loads out of the plane
                if (!int.TryParse(side, out number) || side.Length != 1) return 0;
                return number >= 1 && number <= 4 ? number + 2 : 0;
            }
            if (isShell && side == "NEG") return 1;
            if (isShell && side == "POS") return 2;
            if (!int.TryParse(side, out number) || side.Length != 1) return 0;
            return number >= 1 && number <= 6 ? number : 0;
        }
        private void AddLoad(InpLoadData load, InpKeywordLine keywordLine)
        {
            load.AmplitudeName = keywordLine.Get("AMPLITUDE");
            load.SecondAmplitudeName = keywordLine.Get("FILM AMPLITUDE") ?? keywordLine.Get("RADIATION AMPLITUDE");
            load.CavityName = keywordLine.Get("CAVITY");
            //
            if (keywordLine.GetInt("LOAD CASE") == 2)
            {
                AddImaginaryLoad(load);
                return;
            }
            string name = ReplacePreviousLoads(load);
            // A value of zero only ends the load of a step before
            if ((load.Type == typeof(CLoad) || load.Type == typeof(MomentLoad)) && load.Values.All(value => value == 0)) return;
            AddNamedLoad(load, name);
        }
        private void AddNamedLoad(InpLoadData load, string name)
        {
            HashSet<string> names = new HashSet<string>(_loads.Select(item => item.Name), StringComparer.OrdinalIgnoreCase);
            load.Name = name ?? names.GetNextNumberedKey(load.GetBaseName());
            load.IsNew = true;
            _loads.Add(load);
        }
        private InpLoadData GetRealLoad(InpLoadData load)
        {
            return _loads.FirstOrDefault(item => item.IsNew && item.PhaseDeg == 0 && item.IsSameExceptValues(load));
        }
        private void AddImaginaryLoad(InpLoadData load)
        {
            double phaseDeg;
            double[] values;
            bool[] used;
            InpLoadData real = GetRealLoad(load);
            if (load.Type == typeof(CentrifLoad))
            {
                // The square of the speed is written in full to both load cases of a phase shifted load
                if (real != null && real.Values[0] == load.Values[0])
                {
                    real.PhaseDeg = 45;
                    return;
                }
            }
            else
            {
                double[] realValues = real == null ? new double[load.Values.Length] : real.Values;
                InpComplexValues.Combine(realValues, load.Values, out values, out phaseDeg, out used);
                if (used.All(value => value))
                {
                    load.Values = values;
                    load.PhaseDeg = phaseDeg;
                    if (real != null) _loads.Remove(real);
                    AddNamedLoad(load, real?.Name);
                    return;
                }
            }
            load.PhaseDeg = 90;
            AddNamedLoad(load, null);
        }
        private string ReplacePreviousLoads(InpLoadData load)
        {
            // The first value in a step replaces the one of the step before, the next ones add to it; films and radiations
            // always replace
            if (load.AddFlux) return null;
            bool alwaysReplaces = load.Type == typeof(FilmHeatTransfer) || load.Type == typeof(RadiationHeatTransfer);
            string name = null;
            HashSet<int> ids = null;
            for (int i = 0; i < _loads.Count; i++)
            {
                InpLoadData previous = _loads[i];
                if ((previous.IsNew && !alwaysReplaces) || previous.GetFamily() != load.GetFamily()) continue;
                //
                bool isRemoved;
                if (load.Type == typeof(GravityLoad) || load.Type == typeof(CentrifLoad))
                {
                    isRemoved = previous.IsSameBodyLoad(load);
                    if (isRemoved) load.AddReached(previous, true);
                }
                else
                {
                    if (previous.IsGiven != null &&
                        !previous.IsGiven.Where((given, j) => given && load.IsGiven[j]).Any()) continue;
                    if (ids == null) ids = new HashSet<int>(load.Ids.Select(id => GetLoadId(id, load)));
                    int[] remaining = previous.Ids.Where(id => !ids.Contains(GetLoadId(id, previous))).ToArray();
                    if (remaining.Length == previous.Ids.Length) continue;
                    load.AddReached(previous, remaining.Length == 0 && previous.Ids.Length == load.Ids.Length);
                    //
                    InpLoadData replaced = previous.GetWithout(load.IsGiven);
                    if (remaining.Length > 0)
                    {
                        if (replaced != null)
                        {
                            HashSet<int> remainingIds = new HashSet<int>(remaining);
                            replaced.Ids = previous.Ids.Where(id => !remainingIds.Contains(id)).ToArray();
                            SetRegionFromIds(replaced);
                            replaced.Name = _loads.Select(item => item.Name).ToArray().GetNextNumberedKey(replaced.GetBaseName());
                            _loads.Insert(i + 1, replaced);
                        }
                        previous = _loads[i] = previous.GetClone();
                        previous.Ids = remaining;
                        SetRegionFromIds(previous);
                    }
                    else if (replaced != null) _loads[i] = replaced;
                    isRemoved = remaining.Length == 0 && replaced == null;
                }
                bool isBodyLoad = load.Type == typeof(GravityLoad) || load.Type == typeof(CentrifLoad);
                if (previous.PhaseDeg != 0 && (isRemoved || !isBodyLoad))
                    InpFileReader.AddWarning("The real and the imaginary part of the load '" + previous.Name + "' were replaced.");
                if (isRemoved)
                {
                    if (name == null && previous.Type == load.Type) name = previous.Name;
                    _loads.RemoveAt(i--);
                }
            }
            return name != null && _loads.Any(item => item.Name == name) ? null : name;
        }
        private int GetLoadId(int id, InpLoadData load)
        {
            // The solver knows only one pressure on a shell element
            if (load.Type == typeof(DLoad) && load.FaceKind == "Shell" && id % 10 == 2) return id - 1;
            return id;
        }
        private void SetRegionFromIds(InpLoadData load)
        {
            if (load.IsFaceLoad)
            {
                load.Faces = new HashSet<int>(load.Ids);
                load.RegionName = GetSurfaceName(load.Ids);
            }
            else if (load.NodeRegion != null)
            {
                load.RegionType = RegionTypeEnum.NodeSetName;
                load.RegionName = GetNodeSetName(load.Ids);
            }
            else
            {
                load.RegionType = RegionTypeEnum.ElementSetName;
                load.RegionName = GetElementSetName(load.Ids);
            }
        }
        // Temperatures
        private void ReadTemperature(InpKeywordLine keywordLine, string[] lines, List<string> keptLines)
        {
            // *Temperature, Amplitude=Amp-1
            // Set_1, 100
            // *Temperature, File=Results.frd, Step=1
            DefinedTemperature definedTemperature = new DefinedTemperature("DF", "Region", RegionTypeEnum.NodeSetName, 0);
            if (_step != null && !_step.IsDefinedFieldSupported(definedTemperature))
            {
                keptLines.AddRange(lines);
                return;
            }
            List<InpTemperatureData> temperatures = new List<InpTemperatureData>();
            if (keywordLine.Has("FILE"))
            {
                InpTemperatureData temperature = new InpTemperatureData();
                temperature.FileName = GetFullFileName(keywordLine.Get("FILE"));
                temperature.StepNumber = keywordLine.GetInt("STEP").Value;
                temperatures.Add(temperature);
            }
            foreach (string line in lines)
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                InpNodeRegion region = GetNodeRegion(fields[0], false);
                if (region == null || fields.Skip(2).Any(field => field.Length > 0)) keptLines.Add(line);
                else
                {
                    InpTemperatureData temperature = new InpTemperatureData();
                    temperature.Region = region;
                    temperature.Temperature = InpKeywordLine.ParseDouble(fields[1]);
                    temperature.AmplitudeName = keywordLine.Get("AMPLITUDE");
                    temperature.Lines.Add(line);
                    temperatures.Add(temperature);
                }
            }
            temperatures = JoinNodes(temperatures, temperature => temperature.Region, temperature => temperature.Signature);
            if (temperatures.Count > MaxItemsFromOneKeyword)
            {
                foreach (var temperature in temperatures) keptLines.AddRange(temperature.Lines);
                return;
            }
            foreach (var temperature in temperatures)
            {
                if (temperature.Region != null)
                {
                    SetNodeRegionName(temperature.Region);
                    HashSet<int> nodeIds = new HashSet<int>(temperature.Region.NodeIds);
                    _temperatures.RemoveAll(item => item.Region != null && item.Region.NodeIds.All(nodeIds.Contains));
                }
                temperature.Name = _temperatures.Select(item => item.Name).ToArray().GetNextNumberedKey("Temperature");
                _temperatures.Add(temperature);
            }
        }
        public string GetFullFileName(string fileName)
        {
            fileName = fileName.Trim('"');
            if (!Path.IsPathRooted(fileName) && _folder != null)
            {
                string fullName = Path.Combine(_folder, fileName);
                if (File.Exists(fullName)) return Path.GetFullPath(fullName);
            }
            return fileName;
        }
        // Regions
        private InpNodeRegion GetNodeRegion(string name, bool allowReferencePoint)
        {
            int nodeId;
            FeNodeSet nodeSet = null;
            if (!int.TryParse(name, out nodeId))
            {
                if (!_mesh.NodeSets.TryGetValue(name, out nodeSet) || nodeSet.Labels.Length == 0) return null;
                nodeId = nodeSet.Labels.Length == 1 ? nodeSet.Labels[0] : -1;
            }
            if (allowReferencePoint && nodeId > 0)
            {
                foreach (var entry in _referencePoints)
                {
                    bool isRotation = entry.Value.CreatedFromRefNodeId2 == nodeId;
                    if (isRotation || entry.Value.CreatedFromRefNodeId1 == nodeId)
                        return new InpNodeRegion(entry.Key, RegionTypeEnum.ReferencePointName,
                                                 new int[] { entry.Value.CreatedFromRefNodeId1 }, isRotation);
                }
            }
            if (nodeSet != null) return new InpNodeRegion(nodeSet.Name, RegionTypeEnum.NodeSetName, nodeSet.Labels, false);
            if (!_mesh.Nodes.ContainsKey(nodeId)) return null;
            return new InpNodeRegion(null, RegionTypeEnum.NodeSetName, new int[] { nodeId }, false);
        }
        private static List<T> JoinNodes<T>(List<T> items, Func<T, InpNodeRegion> getRegion, Func<T, string> getSignature)
                                            where T : InpConditionData
        {
            // The nodes given by their ids that share their values form one node set
            T first;
            List<T> joinedItems = new List<T>();
            Dictionary<string, T> signatureItem = new Dictionary<string, T>();
            foreach (T item in items)
            {
                InpNodeRegion region = getRegion(item);
                if (region != null && region.Name == null)
                {
                    string signature = getSignature(item);
                    if (signatureItem.TryGetValue(signature, out first) && getRegion(first).AddNodes(region.NodeIds))
                    {
                        first.Lines.AddRange(item.Lines);
                        continue;
                    }
                    signatureItem[signature] = item;
                }
                joinedItems.Add(item);
            }
            return joinedItems;
        }
        private void SetNodeRegionName(InpNodeRegion region)
        {
            if (region.Name == null) region.Name = GetNodeSetName(region.NodeIds.ToArray());
        }
        private string GetNodeSetName(int[] nodeIds)
        {
            Array.Sort(nodeIds);
            foreach (var entry in _mesh.NodeSets)
            {
                if (!entry.Value.Internal && entry.Value.Labels.Length == nodeIds.Length &&
                    entry.Value.Labels.SequenceEqual(nodeIds)) return entry.Key;
            }
            string name = _mesh.NodeSets.GetNextNumberedKey(AutoCreatedName);
            _mesh.AddNodeSet(new FeNodeSet(name, nodeIds));
            return name;
        }
        private string GetElementSetName(int[] elementIds)
        {
            Array.Sort(elementIds);
            foreach (var entry in _mesh.ElementSets)
            {
                if (!entry.Value.Internal && entry.Value.Labels.Length == elementIds.Length &&
                    entry.Value.Labels.SequenceEqual(elementIds)) return entry.Key;
            }
            string name = _mesh.ElementSets.GetNextNumberedKey(AutoCreatedName);
            _mesh.AddElementSet(new FeElementSet(name, elementIds));
            return name;
        }
        private HashSet<int> GetSurfaceFaces(FeSurface surface)
        {
            HashSet<int> faces;
            if (!_surfaceFaces.TryGetValue(surface.Name, out faces))
            {
                faces = new HashSet<int>();
                foreach (var entry in surface.ElementFaces)
                {
                    foreach (int elementId in _mesh.ElementSets[entry.Value].Labels) faces.Add(10 * elementId + (int)entry.Key);
                }
                _surfaceFaces.Add(surface.Name, faces);
            }
            return faces;
        }
        private string GetSurfaceName(int[] faces)
        {
            foreach (var entry in _mesh.Surfaces)
            {
                if (entry.Value.Type == FeSurfaceType.Element && entry.Value.Valid && entry.Value.ElementFaces != null)
                {
                    HashSet<int> surfaceFaces = GetSurfaceFaces(entry.Value);
                    if (surfaceFaces.Count == faces.Length && surfaceFaces.SetEquals(faces)) return entry.Key;
                }
            }
            //
            string name = _mesh.Surfaces.GetNextNumberedKey(AutoCreatedName);
            FeSurface surface = new FeSurface(name);
            surface.CreatedFrom = FeSurfaceCreatedFrom.Faces;
            foreach (var group in faces.GroupBy(face => (FeFaceName)(face % 10)))
            {
                string elementSetName = FeMesh.GetNextFreeInternalName(_mesh.ElementSets, name + "_" + group.Key);
                _mesh.AddElementSet(new FeElementSet(elementSetName, group.Select(face => face / 10).ToArray()));
                surface.AddElementFace(group.Key, elementSetName);
            }
            _mesh.AddSurface(surface);
            return name;
        }
    }
}
