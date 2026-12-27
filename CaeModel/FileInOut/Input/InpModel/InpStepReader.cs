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
using System.Globalization;
using System.Linq;
using CaeGlobals;
using CaeJob;
using CaeMesh;
using CaeModel;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Reads the steps of a solver deck. A step or a keyword without a counterpart in the model stays a user keyword.
    internal class InpStepReader
    {
        // Variables                                                                                                                
        // The options of the step and the procedure keywords that are read; any other option is reported as not imported
        private static readonly Dictionary<string, string[]> _readOptions = new Dictionary<string, string[]>
        {
            { "*STEP", new string[] { "NAME", "NLGEOM", "INC", "PERTURBATION" } },
            { "*STATIC", new string[] { "SOLVER", "DIRECT" } },
            { "*FREQUENCY", new string[] { "SOLVER", "STORAGE" } },
            { "*COMPLEXFREQUENCY", new string[] { "CORIOLIS" } },
            { "*BUCKLE", new string[] { "SOLVER" } },
            { "*MODALDYNAMIC", new string[] { "SOLVER", "STEADY STATE", "CYCLIC SYMMETRY" } },
            { "*MODALDYNAMICS", new string[] { "SOLVER", "STEADY STATE", "CYCLIC SYMMETRY" } },
            { "*STEADYSTATEDYNAMICS", new string[] { "SOLVER", "HARMONIC", "CYCLIC SYMMETRY" } },
            { "*DYNAMIC", new string[] { "SOLVER", "DIRECT", "ALPHA", "EXPLICIT", "RELATIVE TO ABSOLUTE" } },
            { "*HEATTRANSFER", new string[] { "SOLVER", "DIRECT", "DELTMX", "STEADY STATE" } },
            { "*UNCOUPLEDTEMPERATURE-DISPLACEMENT", new string[] { "SOLVER", "DIRECT", "DELTMX", "STEADY STATE" } },
            { "*COUPLEDTEMPERATURE-DISPLACEMENT", new string[] { "SOLVER", "DIRECT", "DELTMX", "STEADY STATE" } }
        };
        private static readonly HashSet<string> _keptProcedures = new HashSet<string>
        {
            "*CFD", "*CRACKPROPAGATION", "*ELECTROMAGNETICS", "*FEASIBLEDIRECTION", "*GREEN", "*REFINEMESH", "*ROBUSTDESIGN",
            "*SENSITIVITY", "*SUBSTRUCTUREGENERATE", "*VISCO"
        };
        // The solver ends Nlgeom with these procedures
        private static readonly HashSet<string> _linearProcedures = new HashSet<string>
        {
            "*FREQUENCY", "*COMPLEXFREQUENCY", "*BUCKLE", "*MODALDYNAMIC", "*MODALDYNAMICS", "*STEADYSTATEDYNAMICS"
        };
        private readonly FeModel _model;
        private readonly FeMesh _mesh;
        private readonly IDictionary<string, Material> _materials;
        private readonly IDictionary<string, FeReferencePoint> _referencePoints;
        private readonly IDictionary<string, Constraint> _constraints;
        private readonly IDictionary<string, ContactPair> _contactPairs;
        private readonly IDictionary<string, Step> _steps;
        private readonly List<CalculixUserKeyword> _userKeywords;
        private readonly InpConditionReader _conditions;
        private readonly List<string[]> _submodels;
        private readonly List<string[]> _transforms;
        private readonly List<string> _modelBoundaries;
        private Step _previousStep;
        private int _outputFrequency;
        // The solver keeps Nlgeom from step to step: in the imported file, in the file written from the model, and in the steps
        // of the model, whose Nlgeom the writer turns off
        private bool _isNlgeom;
        private bool _isWrittenNlgeom;
        private bool _isModelNlgeom;


        // Properties                                                                                                               
        public CaeGlobals.OrderedDictionary<string, CoordinateSystem> CoordinateSystems { get; }


        // Constructors                                                                                                             
        public InpStepReader(FeModel model, FeMesh mesh, IDictionary<string, Material> materials,
                             IDictionary<string, FeReferencePoint> referencePoints,
                             IDictionary<string, Constraint> constraints, IDictionary<string, ContactPair> contactPairs,
                             IDictionary<string, Amplitude> amplitudes, IDictionary<string, Step> steps,
                             List<CalculixUserKeyword> userKeywords, string folder)
        {
            _model = model;
            _mesh = mesh;
            _materials = materials;
            _referencePoints = referencePoints;
            _constraints = constraints;
            _contactPairs = contactPairs;
            _steps = steps;
            _userKeywords = userKeywords;
            _conditions = new InpConditionReader(mesh, model.Properties.ModelSpace, referencePoints, constraints, amplitudes,
                                                 folder);
            _submodels = new List<string[]>();
            _transforms = new List<string[]>();
            CoordinateSystems = new CaeGlobals.OrderedDictionary<string, CoordinateSystem>("Coordinate Systems",
                                                                                           StringComparer.OrdinalIgnoreCase);
            _modelBoundaries = new List<string>();
            _previousStep = null;
            _outputFrequency = 1;
            _isNlgeom = false;
            _isWrittenNlgeom = false;
            _isModelNlgeom = false;
        }


        // Methods                                                                                                                  
        // The boundary conditions given before the first step hold in the first step
        public void ReadModelBoundary(string[] dataSet)
        {
            _conditions.Read(dataSet);
            _modelBoundaries.Add(string.Join(Environment.NewLine, dataSet));
        }
        public void SetMassSectionNames(Dictionary<string, string> massSectionNames)
        {
            _conditions.SetMassSectionNames(massSectionNames);
        }
        public void AddSubmodel(string[] dataSet)
        {
            _submodels.Add(dataSet);
        }
        public bool ReadModelKeyword(string[] dataSet, IDictionary<string, InitialCondition> initialConditions)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            try
            {
                if (keywordLine.Keyword == "*INITIALCONDITIONS")
                    return _conditions.ReadInitialConditions(dataSet, initialConditions);
                else if (keywordLine.Keyword == "*PHYSICALCONSTANTS") return ReadPhysicalConstants(keywordLine);
                else if (keywordLine.Keyword == "*TRANSFORM")
                {
                    _transforms.Add(dataSet);
                    return true;
                }
            }
            catch (Exception ex)
            {
                InpFileReader.AddWarning("The keyword was kept as a user keyword, because it could not be read (" +
                                         ex.Message + "): " + dataSet[0]);
            }
            return false;
        }
        private bool ReadPhysicalConstants(InpKeywordLine keywordLine)
        {
            // *Physical constants, Absolute zero=-273.15, Stefan Boltzmann=5.67E-11, Newton gravity=6.67E-11
            double undefined = double.PositiveInfinity;
            ModelProperties properties = _model.Properties;
            if (properties.AbsoluteZero != undefined || properties.StefanBoltzmann != undefined ||
                properties.NewtonGravity != undefined ||
                keywordLine.GetOptionTextsExcept(new string[] { "ABSOLUTE ZERO", "STEFAN BOLTZMANN", "NEWTON GRAVITY" }).Length > 0)
                return false;
            //
            double absoluteZero = keywordLine.GetDouble("ABSOLUTE ZERO") ?? undefined;
            double stefanBoltzmann = keywordLine.GetDouble("STEFAN BOLTZMANN") ?? undefined;
            double newtonGravity = keywordLine.GetDouble("NEWTON GRAVITY") ?? undefined;
            properties.AbsoluteZero = absoluteZero;
            properties.StefanBoltzmann = stefanBoltzmann;
            properties.NewtonGravity = newtonGravity;
            return true;
        }
        public void ReadStep(string[][] dataSets, ref int dataSetId)
        {
            // *STEP, NAME=STEP-1, NLGEOM=NO, PERTURBATION -- ABAQUS
            //
            // *STEP, NLGEOM,INC = 1000 -- CALCULIX
            int first = dataSetId;
            int last = first + 1;
            while (last < dataSets.Length)
            {
                string keyword = InpKeywordLine.Normalize(dataSets[last][0].Split(',')[0]);
                if (keyword == "*ENDSTEP" || keyword == "*STEP") break;
                last++;
            }
            bool isClosed = last < dataSets.Length && InpKeywordLine.Normalize(dataSets[last][0].Split(',')[0]) == "*ENDSTEP";
            dataSetId = isClosed ? last : last - 1;
            string[][] stepDataSets = dataSets.Skip(first).Take(last - first).ToArray();
            //
            InpKeywordLine stepLine = new InpKeywordLine(stepDataSets[0][0]);
            bool perturbation = stepLine.Has("PERTURBATION");
            Step step = null;
            int procedureId = -1;
            try
            {
                for (int i = 1; i < stepDataSets.Length && procedureId == -1; i++)
                {
                    string keyword = InpKeywordLine.Normalize(stepDataSets[i][0].Split(',')[0]);
                    if (_keptProcedures.Contains(keyword)) break;
                    if (_readOptions.ContainsKey(keyword)) procedureId = i;
                }
                if (procedureId > 0) step = GetStep(stepDataSets[procedureId]);
                if (step != null) SetStepOptions(step, stepLine);
            }
            catch (Exception ex)
            {
                step = null;
                InpFileReader.AddWarning("The step data could not be read (" + ex.Message + "): " + stepDataSets[0][0]);
            }
            //
            SetNlgeom(step, stepLine, stepDataSets);
            _conditions.BeginStep(step, perturbation);
            if (step == null)
            {
                KeepStep(stepDataSets);
                return;
            }
            //
            CheckReadOptions(stepLine);
            CheckReadOptions(new InpKeywordLine(stepDataSets[procedureId][0]));
            int? stepOutputFrequency = null;
            for (int i = 1; i < stepDataSets.Length; i++)
            {
                if (i == procedureId) continue;
                //
                bool isRead = false;
                InpKeywordLine keywordLine = new InpKeywordLine(stepDataSets[i][0]);
                try
                {
                    isRead = ReadStepKeyword(step, keywordLine, stepDataSets[i], ref stepOutputFrequency);
                }
                catch (Exception ex)
                {
                    InpFileReader.AddWarning("The keyword was kept as a user keyword, because it could not be read (" +
                                             ex.Message + "): " + stepDataSets[i][0]);
                }
                if (!isRead) KeepKeyword(step, string.Join(Environment.NewLine, stepDataSets[i]));
            }
            SetOutputFrequency(step, stepOutputFrequency);
            _conditions.EndStep(step, _userKeywords);
            //
            _steps.Add(step.Name, step);
            _previousStep = step;
        }
        public void Finish()
        {
            foreach (string[] dataSet in _transforms)
            {
                if (!ReadTransform(dataSet)) KeepModelKeyword(string.Join(Environment.NewLine, dataSet));
            }
            // A file without steps
            if (_steps.Count == 0)
            {
                foreach (string text in _modelBoundaries)
                {
                    KeepModelKeyword(text);
                    InpFileReader.AddWarning("The boundary conditions of a file without a step were kept as a user keyword: " +
                                             text.Split('\n')[0].Trim());
                }
            }
            // The writer collects the node sets of the submodel keyword from the boundary conditions
            HashSet<string> regionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in _steps)
            {
                foreach (var bcEntry in entry.Value.BoundaryConditions)
                {
                    if (bcEntry.Value is SubmodelBC) regionNames.Add(bcEntry.Value.RegionName);
                }
            }
            //
            bool isRead = false;
            foreach (var dataSet in _submodels)
            {
                InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
                bool isNode = !keywordLine.Has("TYPE") || keywordLine.GetUpper("TYPE") == "NODE";
                if (!isRead && isNode && keywordLine.Get("INPUT") != null && regionNames.Count > 0 &&
                    keywordLine.GetOptionTextsExcept(new string[] { "TYPE", "INPUT" }).Length == 0)
                {
                    isRead = true;
                    _model.Properties.ModelType = ModelType.Submodel;
                    // The file is expected in the work directory
                    _model.Properties.GlobalResultsFileName = keywordLine.Get("INPUT").Trim('"');
                    foreach (string line in dataSet.Skip(1))
                    {
                        foreach (string name in InpKeywordLine.SplitDataLine(line))
                        {
                            if (name.Length > 0 && !regionNames.Contains(name))
                                InpFileReader.AddWarning("The region '" + name + "' was not imported: " + dataSet[0]);
                        }
                    }
                }
                else KeepModelKeyword(string.Join(Environment.NewLine, dataSet));
            }
        }
        private bool ReadTransform(string[] dataSet)
        {
            // *Transform, Nset=Set_1, Type=C
            // 0, 0, 0, 0, 0, 1
            FeNodeSet nodeSet;
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            string nodeSetName = keywordLine.Get("NSET");
            string type = keywordLine.GetUpper("TYPE") ?? "R";
            string[] fields = dataSet.Length == 2 ? InpKeywordLine.SplitDataLine(dataSet[1]) : new string[0];
            if (nodeSetName == null || !_mesh.NodeSets.TryGetValue(nodeSetName, out nodeSet) || (type != "R" && type != "C") ||
                fields.Length != 6 || fields.Any(field => field.Length == 0) ||
                keywordLine.GetOptionTextsExcept(new string[] { "NSET", "TYPE" }).Length > 0) return false;
            // The transformation holds for everything prescribed at the nodes, while the model has it on a boundary condition
            HashSet<int> nodeIds = new HashSet<int>(nodeSet.Labels);
            List<DisplacementRotation> displacements = new List<DisplacementRotation>();
            foreach (Step step in _steps.Values)
            {
                foreach (BoundaryCondition boundaryCondition in step.BoundaryConditions.Values)
                {
                    if (boundaryCondition is TemperatureBC || !AreAnyNodesInRegion(boundaryCondition, nodeIds)) continue;
                    if (!(boundaryCondition is DisplacementRotation displacement) ||
                        !string.Equals(displacement.RegionName, nodeSet.Name, StringComparison.OrdinalIgnoreCase) ||
                        displacement.CoordinateSystemName != CoordinateSystem.DefaultCoordinateSystemName) return false;
                    displacements.Add(displacement);
                }
                foreach (Load load in step.Loads.Values)
                {
                    if ((load is CLoad || load is MomentLoad) && AreAnyNodesInRegion(load, nodeIds)) return false;
                }
            }
            if (displacements.Count == 0) return false;
            //
            double[] values;
            try { values = fields.Select(InpKeywordLine.ParseDouble).ToArray(); }
            catch (FormatException) { return false; }
            Vec3D first = new Vec3D(values.Take(3).ToArray());
            Vec3D second = new Vec3D(values.Skip(3).ToArray());
            Vec3D axisX = first;
            Vec3D axisY = second;
            if (type == "C")
            {
                // The model has the axis of the cylindrical system normal to the directions to the two points
                Vec3D axisZ = second - first;
                if (axisZ.Normalize() == 0) return false;
                axisX = Vec3D.CrossProduct(Math.Abs(axisZ.X) < 0.9 ? new Vec3D(1, 0, 0) : new Vec3D(0, 1, 0), axisZ);
                axisX.Normalize();
                axisY = Vec3D.CrossProduct(axisZ, axisX);
            }
            if (Vec3D.CrossProduct(axisX, axisY).Len < 1E-6 * axisX.Len * axisY.Len || axisX.Len == 0) return false;
            bool twoD = _model.Properties.ModelSpace.IsTwoD();
            if (twoD && (axisX.Z != 0 || axisY.Z != 0)) return false;
            //
            string name = CoordinateSystems.GetNextNumberedKey("Transform");
            CoordinateSystem coordinateSystem =
                InpSectionReader.GetCoordinateSystem(name, type == "C" ? first.Coor : new double[3], axisX.Coor, axisY.Coor, twoD);
            if (type == "C") coordinateSystem.Type = CoordinateSystemTypeEnum.Cylindrical;
            CoordinateSystems.Add(name, coordinateSystem);
            foreach (DisplacementRotation displacement in displacements) displacement.CoordinateSystemName = name;
            return true;
        }
        private bool AreAnyNodesInRegion(IMultiRegion item, HashSet<int> nodeIds)
        {
            FeNodeSet nodeSet;
            return item.RegionType == RegionTypeEnum.NodeSetName && _mesh.NodeSets.TryGetValue(item.RegionName, out nodeSet) &&
                   nodeSet.Labels.Any(nodeIds.Contains);
        }
        private static void CheckReadOptions(InpKeywordLine keywordLine)
        {
            foreach (string option in keywordLine.GetOptionTextsExcept(_readOptions[keywordLine.Keyword]))
                InpFileReader.AddWarning("The option '" + option + "' was not imported: " + keywordLine.Line);
        }
        private void KeepStep(string[][] stepDataSets)
        {
            foreach (var dataSet in stepDataSets)
            {
                string keyword = InpKeywordLine.Normalize(dataSet[0].Split(',')[0]);
                if (keyword == "*FREQUENCY" || keyword == "*COMPLEXFREQUENCY" || keyword == "*GREEN")
                    _conditions.RemoveBoundaryValues();
                if (InpConditionReader.IsConditionKeyword(keyword)) _conditions.Read(dataSet);
                else SetOutputFrequency(dataSet[0]);
            }
            _conditions.EndKeptStep(GetKeptTimePeriod(stepDataSets));
            // The boundary conditions given before the steps hold also in a step before the first step of the model
            if (_previousStep == null)
            {
                foreach (string text in _modelBoundaries) KeepModelKeyword(text);
                _modelBoundaries.Clear();
            }
            //
            List<string> lines = stepDataSets.SelectMany(dataSet => dataSet).ToList();
            lines.Add("*End step");
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(string.Join(Environment.NewLine, lines));
            userKeyword.Parent = _previousStep == null ? "Model" : new InpAfterStep(_previousStep);
            _userKeywords.Add(userKeyword);
            InpFileReader.AddWarning("The step has no counterpart in the model and was kept as a user keyword: " +
                                     (stepDataSets.Length > 1 ? stepDataSets[1][0] : stepDataSets[0][0]));
        }
        private static double GetKeptTimePeriod(string[][] stepDataSets)
        {
            foreach (var dataSet in stepDataSets)
            {
                if (InpKeywordLine.Normalize(dataSet[0].Split(',')[0]) != "*VISCO") continue;
                double period;
                string[] fields = dataSet.Length > 1 ? InpKeywordLine.SplitDataLine(dataSet[1]) : new string[0];
                if (!HasValue(fields, 1)) return 1;
                bool isNumber = double.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out period);
                return isNumber ? period : double.NaN;
            }
            return double.NaN;
        }
        private void KeepModelKeyword(string text)
        {
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(text);
            userKeyword.Parent = "Model";
            _userKeywords.Add(userKeyword);
        }
        private void KeepKeyword(Step step, string text)
        {
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(text);
            userKeyword.Parent = step;
            _userKeywords.Add(userKeyword);
        }
        // Step
        private void SetStepOptions(Step step, InpKeywordLine stepLine)
        {
            step.Name = _steps.GetNextNumberedKey("Step");
            step.FieldOutputs.Clear();
            step.Perturbation = stepLine.Has("PERTURBATION");
            //
            int? maxIncrements = stepLine.GetInt("INC");
            if (maxIncrements != null)
            {
                step.MaxIncrements = maxIncrements.Value;
                // The number of increments is written only for the steps with the increments given
                if (step is StaticStep && step.IncrementationType == IncrementationTypeEnum.Default &&
                    maxIncrements.Value != new StaticStep("Static").MaxIncrements)
                    step.IncrementationType = IncrementationTypeEnum.Automatic;
            }
        }
        private void SetNlgeom(Step step, InpKeywordLine stepLine, string[][] stepDataSets)
        {
            bool isGiven = stepLine.Has("NLGEOM");
            bool isOn = stepLine.IsOn("NLGEOM");
            bool isLinearProcedure = stepDataSets.Any(x => _linearProcedures.Contains(
                                                          InpKeywordLine.Normalize(x[0].Split(',')[0])));
            if (isGiven) _isNlgeom = isOn;
            //
            if (step == null)
            {
                if (isGiven) _isWrittenNlgeom = isOn;
            }
            else
            {
                step.Nlgeom = isOn || (_isNlgeom && step.IsNlgeomSupported() && !step.Perturbation);
                string nlgeom = stepLine.GetUpper("NLGEOM");
                if (isOn && nlgeom != null && nlgeom != "YES")
                    InpFileReader.AddWarning("The solver turns the nonlinear geometry off only with 'Nlgeom=No', so it was " +
                                             "imported as turned on: " + stepLine.Line);
                //
                bool isWriterAble = _isModelNlgeom && !IsNlgeomByMaterial();
                if (step.Nlgeom)
                {
                    _isWrittenNlgeom = true;
                    _isModelNlgeom = true;
                }
                else if (isWriterAble)
                {
                    if (step.IsNlgeomSupported())
                    {
                        _isWrittenNlgeom = false;
                        _isModelNlgeom = false;
                    }
                }
                else if (isGiven && !isOn && !isLinearProcedure && (_isWrittenNlgeom || IsNlgeomByMaterial()))
                    InpFileReader.AddWarning("The option 'Nlgeom=No' was not imported and the solver uses the nonlinear " +
                                             "geometry: " + stepLine.Line);
            }
            if (isLinearProcedure)
            {
                _isNlgeom = false;
                _isWrittenNlgeom = false;
            }
        }
        // The solver turns Nlgeom on by itself for the hyperelastic materials
        private bool IsNlgeomByMaterial()
        {
            return _materials.Values.Concat(_model.Materials.Values)
                                    .Any(material => material.Properties.Any(property => property is Hyperelastic));
        }
        private Step GetStep(string[] dataSet)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            string keyword = keywordLine.Keyword;
            string[] fields = dataSet.Length > 1 ? InpKeywordLine.SplitDataLine(dataSet[1]) : new string[0];
            Step step;
            if (keyword == "*STATIC")
            {
                StaticStep staticStep = new StaticStep("Static");
                SetIncrementation(staticStep, keywordLine, fields, 1E-6, 1E30);
                step = staticStep;
            }
            else if (keyword == "*FREQUENCY") step = GetFrequencyStep(keywordLine, fields);
            else if (keyword == "*COMPLEXFREQUENCY")
            {
                if (!keywordLine.Has("CORIOLIS")) return null;
                ComplexFrequencyStep complexFrequencyStep = new ComplexFrequencyStep("ComplexFrequency");
                if (HasValue(fields, 0)) complexFrequencyStep.NumOfFrequencies = GetInt(fields, 0);
                step = complexFrequencyStep;
            }
            else if (keyword == "*BUCKLE")
            {
                BuckleStep buckleStep = new BuckleStep("Buckle");
                if (HasValue(fields, 0)) buckleStep.NumOfBucklingFactors = GetInt(fields, 0);
                if (HasValue(fields, 1)) buckleStep.Accuracy = GetDouble(fields, 1);
                CheckReadFields(dataSet, fields, 2);
                step = buckleStep;
            }
            else if (keyword == "*MODALDYNAMIC" || keyword == "*MODALDYNAMICS")
                step = GetModalDynamicsStep(keywordLine, dataSet, fields);
            else if (keyword == "*STEADYSTATEDYNAMICS") step = GetSteadyStateDynamicsStep(keywordLine, fields);
            else if (keyword == "*DYNAMIC") step = GetDynamicStep(keywordLine, fields);
            else
            {
                HeatTransferStep heatStep;
                if (keyword == "*HEATTRANSFER") heatStep = new HeatTransferStep("Heat");
                else if (keyword == "*UNCOUPLEDTEMPERATURE-DISPLACEMENT")
                    heatStep = new UncoupledTempDispStep("UncoupledTempDispStep");
                else heatStep = new CoupledTempDispStep("CoupledTempDispStep");
                heatStep.SteadyState = keywordLine.Has("STEADY STATE");
                double? deltmx = keywordLine.GetDouble("DELTMX");
                if (deltmx != null) heatStep.Deltmx = deltmx.Value;
                SetIncrementation(heatStep, keywordLine, fields, 1E-6, 1E30);
                step = heatStep;
            }
            // Solver
            string solver = keywordLine.GetUpper("SOLVER");
            if (solver != null)
            {
                SolverTypeEnum solverType;
                if (Enum.TryParse(solver, true, out solverType) && Enum.IsDefined(typeof(SolverTypeEnum), solverType))
                    step.SolverType = solverType;
                else InpFileReader.AddWarning("The solver '" + keywordLine.Get("SOLVER") + "' was not imported: " + dataSet[0]);
            }
            return step;
        }
        private static void SetIncrementation(StaticStep step, InpKeywordLine keywordLine, string[] fields, double minRatio,
                                              double max)
        {
            bool direct = keywordLine.IsOn("DIRECT");
            step.Direct = direct;
            step.IncrementationType = direct ? IncrementationTypeEnum.Direct :
                                      fields.Length > 0 ? IncrementationTypeEnum.Automatic : IncrementationTypeEnum.Default;
            if (fields.Length == 0) return;
            // The solver replaces the missing and the zero values
            double period = GetDouble(fields, 1);
            if (period <= 0) period = 1;
            double initial = GetDouble(fields, 0);
            if (initial <= 0) initial = period;
            double min = Math.Abs(GetDouble(fields, 2));
            if (min < minRatio * period) min = Math.Min(initial, minRatio * period);
            if (Math.Abs(GetDouble(fields, 3)) >= 1E-10) max = Math.Abs(GetDouble(fields, 3));
            // The time period limits the increments, so it is set first
            step.TimePeriod = period;
            step.InitialTimeIncrement = initial;
            step.MinTimeIncrement = min;
            step.MaxTimeIncrement = max;
        }
        private static FrequencyStep GetFrequencyStep(InpKeywordLine keywordLine, string[] fields)
        {
            FrequencyStep frequencyStep = new FrequencyStep("Frequency");
            frequencyStep.Storage = keywordLine.GetUpper("STORAGE") == "YES";
            if (HasValue(fields, 0)) frequencyStep.NumOfFrequencies = GetInt(fields, 0);
            if (HasValue(fields, 2) && GetDouble(fields, 2) > 0) frequencyStep.UpperFrequency = GetDouble(fields, 2);
            if (HasValue(fields, 1) && (GetDouble(fields, 1) != 0 || double.IsNaN(frequencyStep.UpperFrequency)))
                frequencyStep.LowerFrequency = GetDouble(fields, 1);
            return frequencyStep;
        }
        private ModalDynamicsStep GetModalDynamicsStep(InpKeywordLine keywordLine, string[] dataSet, string[] fields)
        {
            ModalDynamicsStep modalStep = new ModalDynamicsStep("ModalDynamics");
            modalStep.SteadyState = keywordLine.Has("STEADY STATE");
            if (modalStep.SteadyState)
            {
                if (HasValue(fields, 1)) modalStep.RelativeError = GetDouble(fields, 1);
                double initial = GetDouble(fields, 0);
                if (initial > 0)
                {
                    if (initial > modalStep.TimePeriod) modalStep.TimePeriod = initial;
                    modalStep.InitialTimeIncrement = initial;
                }
            }
            else
            {
                double period = GetDouble(fields, 1);
                modalStep.TimePeriod = period > 0 ? period : 1;
                double initial = GetDouble(fields, 0);
                modalStep.InitialTimeIncrement = initial > 0 ? initial : modalStep.TimePeriod;
            }
            CheckReadFields(dataSet, fields, 2);
            CheckCyclicSymmetry(keywordLine);
            return modalStep;
        }
        private SteadyStateDynamicsStep GetSteadyStateDynamicsStep(InpKeywordLine keywordLine, string[] fields)
        {
            SteadyStateDynamicsStep steadyStep = new SteadyStateDynamicsStep("SteadyStateDynamics");
            steadyStep.Harmonic = keywordLine.GetUpper("HARMONIC") != "NO";
            steadyStep.UpperFrequency = Math.Max(GetDouble(fields, 1), GetDouble(fields, 0));
            steadyStep.LowerFrequency = GetDouble(fields, 0);
            steadyStep.NumDataPoints = HasValue(fields, 2) ? GetInt(fields, 2) : 20;
            steadyStep.Bias = HasValue(fields, 3) ? GetDouble(fields, 3) : 3;
            if (!steadyStep.Harmonic)
            {
                steadyStep.NumFourierTerms = HasValue(fields, 4) ? GetInt(fields, 4) : 20;
                steadyStep.TimeLower = GetDouble(fields, 5);
                steadyStep.TimeUpper = HasValue(fields, 6) ? GetDouble(fields, 6) : 1;
            }
            CheckCyclicSymmetry(keywordLine);
            return steadyStep;
        }
        private static DynamicStep GetDynamicStep(InpKeywordLine keywordLine, string[] fields)
        {
            // *Dynamic, Solver = Pardiso, Alpha = -0.06, Explicit = 1, Relative to absolute
            // 0.1, 1, 1E-05, 0.1
            DynamicStep dynamicStep = new DynamicStep("Dynamic");
            double? alpha = keywordLine.GetDouble("ALPHA");
            if (alpha != null) dynamicStep.Alpha = alpha.Value;
            if (keywordLine.Has("EXPLICIT"))
            {
                int procedure = keywordLine.GetInt("EXPLICIT") ?? (int)SolutionProcedureEnum.ExplicitExplicit;
                if (!Enum.IsDefined(typeof(SolutionProcedureEnum), procedure)) return null;
                dynamicStep.SolutionProcedure = (SolutionProcedureEnum)procedure;
            }
            dynamicStep.RelativeToAbsolute = keywordLine.Has("RELATIVE TO ABSOLUTE");
            double period = GetDouble(fields, 1);
            SetIncrementation(dynamicStep, keywordLine, fields, 1E-10, period > 0 ? period : 1);
            return dynamicStep;
        }
        private void CheckCyclicSymmetry(InpKeywordLine keywordLine)
        {
            if (keywordLine.Has("CYCLIC SYMMETRY") && !HasCyclicSymmetry())
                InpFileReader.AddWarning("The option 'Cyclic symmetry' was not imported: " + keywordLine.Line);
        }
        private bool HasCyclicSymmetry()
        {
            return _constraints.Values.Any(constraint => constraint is CyclicSymmetry);
        }
        private static void CheckReadFields(string[] dataSet, string[] fields, int numOfRead)
        {
            if (fields.Skip(numOfRead).Any(field => field.Length > 0))
                InpFileReader.AddWarning("Only the first " + numOfRead + " values were imported: " + dataSet[0] + " | " +
                                         dataSet[1]);
        }
        private static bool HasValue(string[] fields, int index)
        {
            return fields.Length > index && fields[index].Length > 0;
        }
        private static int GetInt(string[] fields, int index)
        {
            return HasValue(fields, index) ? (int)InpKeywordLine.ParseDouble(fields[index]) : 0;
        }
        private static double GetDouble(string[] fields, int index)
        {
            return HasValue(fields, index) ? InpKeywordLine.ParseDouble(fields[index]) : 0;
        }
        // Step keywords
        private bool ReadStepKeyword(Step step, InpKeywordLine keywordLine, string[] lines, ref int? stepOutputFrequency)
        {
            string keyword = keywordLine.Keyword;
            if (InpConditionReader.IsConditionKeyword(keyword))
            {
                _conditions.Read(lines);
                return true;
            }
            else if (keyword == "*NOANALYSIS")
            {
                step.RunAnalysis = false;
                return true;
            }
            else if (keyword == "*MODALDAMPING") return ReadModalDamping(step, keywordLine, lines);
            else if (keyword == "*DAMPING") return ReadDamping(step, keywordLine);
            else if (keyword == "*CONTROLS") return ReadControls(step, keywordLine, lines);
            else if (keyword == "*SELECTCYCLICSYMMETRYMODES")
            {
                if (!(step is FrequencyStep frequencyStep) || !HasCyclicSymmetry()) return false;
                frequencyStep.CyclicSymmetryModeMin = keywordLine.GetInt("NMIN") ?? int.MinValue;
                frequencyStep.CyclicSymmetryModeMax = keywordLine.GetInt("NMAX") ?? int.MinValue;
                return true;
            }
            else if (keyword == "*OUTPUT")
            {
                if (keywordLine.GetOptionTextsExcept(new string[] { "FREQUENCY" }).Length > 0) return false;
                ReadOutputFrequency(keywordLine, ref stepOutputFrequency);
                return true;
            }
            //
            string type = keyword.TrimStart('*');
            if (type == "NODEFILE" || type == "NODEOUTPUT" || type == "ELFILE" || type == "ELEMENTFILE" ||
                type == "ELEMENTOUTPUT" || type == "CONTACTFILE" || type == "CONTACTOUTPUT" || type == "NODEPRINT" ||
                type == "ELPRINT" || type == "CONTACTPRINT" || type == "SECTIONPRINT")
            {
                // The solver skips such an output
                if (keywordLine.GetInt("FREQUENCY") == 0)
                {
                    InpFileReader.AddWarning("The output with the frequency of 0 was not imported: " + lines[0]);
                    return true;
                }
                ReadOutputFrequency(keywordLine, ref stepOutputFrequency);
                if (type == "SECTIONPRINT") return ReadSectionHistoryOutput(step, keywordLine, lines);
                else if (type.EndsWith("PRINT")) return ReadHistoryOutput(step, keywordLine, lines);
                else return ReadFieldOutput(step, keywordLine, lines);
            }
            return false;
        }
        private static bool ReadModalDamping(Step step, InpKeywordLine keywordLine, string[] lines)
        {
            ModalDamping damping;
            if (step is ModalDynamicsStep modalStep) damping = modalStep.ModalDamping;
            else if (step is SteadyStateDynamicsStep steadyStep) damping = steadyStep.ModalDamping;
            else return false;
            if (lines.Length < 2 || keywordLine.GetOptionTextsExcept(new string[] { "RAYLEIGH" }).Length > 0 ||
                damping.DampingType != ModalDampingTypeEnum.Off) return false;
            //
            if (keywordLine.Has("RAYLEIGH"))
            {
                string[] fields = InpKeywordLine.SplitDataLine(lines[1]);
                damping.Alpha = GetDouble(fields, 2);
                damping.Beta = GetDouble(fields, 3);
                damping.DampingType = ModalDampingTypeEnum.Rayleigh;
                return true;
            }
            //
            List<DampingRatioAndRange> ratios = new List<DampingRatioAndRange>();
            foreach (string line in lines.Skip(1))
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                int lowest = GetInt(fields, 0);
                ratios.Add(new DampingRatioAndRange(GetDouble(fields, 2), lowest,
                                                    HasValue(fields, 1) ? GetInt(fields, 1) : lowest));
            }
            if (ratios.Count == 1 && ratios[0].LowestMode == 1 && ratios[0].HighestMode == 1000000)
            {
                damping.ViscousDampingRatio = ratios[0].DampingRatio;
                damping.DampingType = ModalDampingTypeEnum.Constant;
            }
            else
            {
                damping.DampingRatiosAndRanges = ratios;
                damping.DampingType = ModalDampingTypeEnum.Direct;
            }
            return true;
        }
        private static bool ReadDamping(Step step, InpKeywordLine keywordLine)
        {
            if (step.GetType() != typeof(DynamicStep) ||
                keywordLine.GetOptionTextsExcept(new string[] { "ALPHA", "BETA" }).Length > 0) return false;
            //
            Damping damping = ((DynamicStep)step).Damping;
            damping.Alpha = keywordLine.GetDouble("ALPHA") ?? 0;
            damping.Beta = keywordLine.GetDouble("BETA") ?? 0;
            damping.DampingType = DampingTypeEnum.Rayleigh;
            return true;
        }
        private static bool ReadControls(Step step, InpKeywordLine keywordLine, string[] lines)
        {
            if (keywordLine.Has("RESET"))
            {
                step.StepControls.AddParameter(new ResetStepControlParameter());
                return true;
            }
            string type = keywordLine.GetUpper("PARAMETERS");
            string[] first = lines.Length > 1 ? InpKeywordLine.SplitDataLine(lines[1]) : new string[0];
            string[] second = lines.Length > 2 ? InpKeywordLine.SplitDataLine(lines[2]) : new string[0];
            if (type == "TIMEINCREMENTATION")
            {
                // The values the solver does not use are not written
                if (HasValue(first, 6) || HasValue(first, 8) || HasValue(first, 9) || HasValue(second, 4) ||
                    HasValue(second, 5) || HasValue(second, 7)) return false;
                TimeIncrementationStepControlParameter parameter = new TimeIncrementationStepControlParameter();
                if (HasValue(first, 0)) parameter.I0 = GetInt(first, 0);
                if (HasValue(first, 1)) parameter.IR = GetInt(first, 1);
                if (HasValue(first, 2)) parameter.IP = GetInt(first, 2);
                if (HasValue(first, 3)) parameter.IC = GetInt(first, 3);
                if (HasValue(first, 4)) parameter.IL = GetInt(first, 4);
                if (HasValue(first, 5)) parameter.IG = GetInt(first, 5);
                if (HasValue(first, 7)) parameter.IA = GetInt(first, 7);
                if (HasValue(second, 0)) parameter.Df = GetDouble(second, 0);
                if (HasValue(second, 1)) parameter.DC = GetDouble(second, 1);
                if (HasValue(second, 2)) parameter.DB = GetDouble(second, 2);
                if (HasValue(second, 3)) parameter.DA = GetDouble(second, 3);
                if (HasValue(second, 6)) parameter.DD = GetDouble(second, 6);
                step.StepControls.AddParameter(parameter);
            }
            else if (type == "FIELD")
            {
                FieldStepControlParameter parameter = new FieldStepControlParameter();
                if (HasValue(first, 0)) parameter.Rna = GetDouble(first, 0);
                if (HasValue(first, 1)) parameter.Cna = GetDouble(first, 1);
                if (HasValue(first, 2)) parameter.Q0a = GetDouble(first, 2);
                if (HasValue(first, 3)) parameter.Qua = GetDouble(first, 3);
                if (HasValue(first, 4)) parameter.Rpa = GetDouble(first, 4);
                if (HasValue(first, 5)) parameter.Ea = GetDouble(first, 5);
                if (HasValue(first, 6)) parameter.Cea = GetDouble(first, 6);
                if (HasValue(first, 7)) parameter.Rla = GetDouble(first, 7);
                step.StepControls.AddParameter(parameter);
            }
            else if (type == "CONTACT")
            {
                ContactStepControlParameter parameter = new ContactStepControlParameter();
                if (HasValue(first, 0)) parameter.Delcon = GetDouble(first, 0);
                if (HasValue(first, 1)) parameter.Alea = GetDouble(first, 1);
                if (HasValue(first, 2)) parameter.Kscalemax = GetInt(first, 2);
                if (HasValue(first, 3)) parameter.Itf2f = GetInt(first, 3);
                step.StepControls.AddParameter(parameter);
            }
            else return false;
            return true;
        }
        // Output frequency
        private void ReadOutputFrequency(InpKeywordLine keywordLine, ref int? stepOutputFrequency)
        {
            int? frequency = keywordLine.GetInt("FREQUENCY");
            if (frequency == null) return;
            // All outputs of a step share one frequency
            if (stepOutputFrequency != null && stepOutputFrequency != frequency)
                InpFileReader.AddWarning("The output frequency replaces the frequency of " + stepOutputFrequency +
                                         " given before: " + keywordLine.Line);
            stepOutputFrequency = frequency;
        }
        private void SetOutputFrequency(string line)
        {
            int? frequency = new InpKeywordLine(line).GetInt("FREQUENCY");
            if (frequency > 0) _outputFrequency = frequency.Value;
        }
        private void SetOutputFrequency(Step step, int? stepOutputFrequency)
        {
            // The solver keeps the frequency of the step before
            bool isPreviousSet = _previousStep != null && _previousStep.OutputFrequency != int.MinValue;
            if (stepOutputFrequency > 0) _outputFrequency = stepOutputFrequency.Value;
            //
            if (stepOutputFrequency == null) step.OutputFrequency = _outputFrequency == 1 ? int.MinValue : _outputFrequency;
            else if (stepOutputFrequency == 1 && isPreviousSet) step.OutputFrequency = int.MinValue;
            else step.OutputFrequency = stepOutputFrequency.Value;
        }
        // Outputs
        private static int GetVariables(Type type, string[] lines, HashSet<string> skipped, out List<string> unknown)
        {
            int variables = 0;
            unknown = new List<string>();
            foreach (string line in lines.Skip(1))
            {
                foreach (string field in InpKeywordLine.SplitDataLine(line))
                {
                    string name = InpKeywordLine.Normalize(field);
                    if (name.Length == 0 || skipped.Contains(name)) continue;
                    if (Enum.GetNames(type).Contains(name)) variables |= (int)Enum.Parse(type, name);
                    else unknown.Add(name);
                }
            }
            return variables;
        }
        private bool ReadFieldOutput(Step step, InpKeywordLine keywordLine, string[] lines)
        {
            // *Node file, Last iterations, Contact elements, Global=No
            // U, RF, NT
            string keyword = keywordLine.Keyword;
            bool isContact = keyword.StartsWith("*CONTACT");
            bool isNode = keyword.StartsWith("*NODE");
            List<string> options = new List<string>() { "FREQUENCY", "LAST ITERATIONS", "CONTACT ELEMENTS" };
            if (!isContact) options.Add("GLOBAL");
            if (!isContact && !isNode) options.Add("OUTPUT");
            if (keywordLine.GetOptionTextsExcept(options).Length > 0) return false;
            //
            FieldOutput fieldOutput;
            List<string> unknown;
            Type type = isNode ? typeof(NodalFieldVariable) :
                        isContact ? typeof(ContactFieldVariable) : typeof(ElementFieldVariable);
            int variables = GetVariables(type, lines, new HashSet<string>() { "NOE" }, out unknown);
            bool hasNoErrors = lines.Skip(1).SelectMany(InpKeywordLine.SplitDataLine).Any(field => field.ToUpper() == "NOE");
            if (variables == 0) return false;
            //
            if (type == typeof(ElementFieldVariable) && !hasNoErrors)
            {
                // The solver adds the error of the stresses by itself
                ElementFieldVariable errors = ElementFieldVariable.ERR | ElementFieldVariable.HER | ElementFieldVariable.ZZS;
                if (((ElementFieldVariable)variables).HasFlag(ElementFieldVariable.S) && (variables & (int)errors) == 0)
                    variables |= (int)ElementFieldVariable.ERR;
            }
            //
            if (isNode)
                fieldOutput = new NodalFieldOutput(step.FieldOutputs.GetNextNumberedKey("NF-Output"),
                                                   (NodalFieldVariable)variables);
            else if (isContact)
                fieldOutput = new ContactFieldOutput(step.FieldOutputs.GetNextNumberedKey("CF-Output"),
                                                     (ContactFieldVariable)variables);
            else
            {
                ElementFieldOutput elementOutput = new ElementFieldOutput(step.FieldOutputs.GetNextNumberedKey("EF-Output"),
                                                                          (ElementFieldVariable)variables);
                string output = keywordLine.GetUpper("OUTPUT");
                if (output == "2D") elementOutput.Output = ElementFieldOutputOutputEnum.TwoD;
                else if (output == "3D") elementOutput.Output = ElementFieldOutputOutputEnum.ThreeD;
                fieldOutput = elementOutput;
            }
            fieldOutput.LastIterations = keywordLine.Has("LAST ITERATIONS");
            fieldOutput.ContactElements = keywordLine.Has("CONTACT ELEMENTS");
            if (!isContact) fieldOutput.Global = keywordLine.GetUpper("GLOBAL") != "NO";
            step.FieldOutputs.Add(fieldOutput.Name, fieldOutput);
            KeepUnknownVariables(step, keywordLine, unknown);
            return true;
        }
        private bool ReadHistoryOutput(Step step, InpKeywordLine keywordLine, string[] lines)
        {
            // *Node print, Nset=Internal_Selection-7_Fz, Totals=Only, Global=Yes
            // U, RF, NT
            string keyword = keywordLine.Keyword;
            bool isContact = keyword == "*CONTACTPRINT";
            bool isNode = keyword == "*NODEPRINT";
            string[] options = isContact ? new string[] { "FREQUENCY", "TOTALS", "MASTER", "SLAVE" } :
                                           new string[] { "FREQUENCY", "TOTALS", "GLOBAL", isNode ? "NSET" : "ELSET" };
            TotalsTypeEnum totals = TotalsTypeEnum.No;
            if (keywordLine.GetOptionTextsExcept(options).Length > 0 ||
                (keywordLine.Has("TOTALS") && !Enum.TryParse(keywordLine.GetUpper("TOTALS"), true, out totals))) return false;
            //
            HistoryOutput historyOutput;
            List<string> unknown;
            Type type = isNode ? typeof(NodalHistoryVariable) : isContact ? typeof(ContactHistoryVariable) :
                                                                            typeof(ElementHistoryVariable);
            int variables = GetVariables(type, lines, new HashSet<string>(), out unknown);
            if (variables == 0) return false;
            bool isGlobal = keywordLine.GetUpper("GLOBAL") == "YES";
            //
            if (isNode)
            {
                FeNodeSet nodeSet;
                string nodeSetName = keywordLine.Get("NSET");
                if (nodeSetName == null || !_mesh.NodeSets.TryGetValue(nodeSetName, out nodeSet)) return false;
                //
                string regionName = nodeSet.Name;
                RegionTypeEnum regionType = RegionTypeEnum.NodeSetName;
                foreach (var entry in _referencePoints)
                {
                    // The output of a reference point is written also for its rotation node
                    if (nodeSet.Labels.Length != 1) break;
                    bool isRotation = nodeSet.Labels[0] == entry.Value.CreatedFromRefNodeId2 &&
                                      nodeSet.Name.Contains(FeReferencePoint.RotName);
                    if (isRotation && step.HistoryOutputs.Values.OfType<NodalHistoryOutput>().Any(
                        item => item.RegionType == RegionTypeEnum.ReferencePointName && item.RegionName == entry.Key &&
                                item.Global == isGlobal && item.TotalsType == totals && (int)item.Variables == variables))
                    {
                        KeepUnknownVariables(step, keywordLine, unknown);
                        return true;
                    }
                    if (nodeSet.Labels[0] == entry.Value.CreatedFromRefNodeId1 && nodeSet.Name.Contains(FeReferencePoint.RefName))
                    {
                        regionName = entry.Key;
                        regionType = RegionTypeEnum.ReferencePointName;
                    }
                }
                // The nodes of the reference points do not stay in the mesh
                if (regionType == RegionTypeEnum.NodeSetName && _conditions.AreReferencePointNodes(nodeSet.Labels)) return false;
                historyOutput = new NodalHistoryOutput(step.HistoryOutputs.GetNextNumberedKey("NH-Output"),
                                                       (NodalHistoryVariable)variables, regionName, regionType);
            }
            else if (isContact)
            {
                string contactPairName = GetContactPairName(keywordLine.Get("MASTER"), keywordLine.Get("SLAVE"));
                if (contactPairName == null) return false;
                // The surfaces are written only for the contact forces
                bool isForce = ((ContactHistoryVariable)variables).HasFlag(ContactHistoryVariable.CF);
                if (keywordLine.Has("MASTER") != isForce) return false;
                historyOutput = new ContactHistoryOutput(step.HistoryOutputs.GetNextNumberedKey("CH-Output"),
                                                         (ContactHistoryVariable)variables, contactPairName);
            }
            else
            {
                FeElementSet elementSet;
                string elementSetName = keywordLine.Get("ELSET");
                if (elementSetName == null || !_mesh.ElementSets.TryGetValue(elementSetName, out elementSet)) return false;
                historyOutput = new ElementHistoryOutput(step.HistoryOutputs.GetNextNumberedKey("EH-Output"),
                                                         (ElementHistoryVariable)variables, elementSet.Name,
                                                         RegionTypeEnum.ElementSetName);
            }
            historyOutput.TotalsType = totals;
            if (!isContact) historyOutput.Global = isGlobal;
            step.HistoryOutputs.Add(historyOutput.Name, historyOutput);
            KeepUnknownVariables(step, keywordLine, unknown);
            return true;
        }
        private bool ReadSectionHistoryOutput(Step step, InpKeywordLine keywordLine, string[] lines)
        {
            // *Section print, Surface=Surface-1, Name=SP-1
            // SOF, SOM, SOAREA
            FeSurface surface;
            List<string> unknown;
            string name = keywordLine.Get("NAME");
            string surfaceName = keywordLine.Get("SURFACE");
            int variables = GetVariables(typeof(SectionHistoryVariableEnum), lines, new HashSet<string>(), out unknown);
            if (keywordLine.GetOptionTextsExcept(new string[] { "SURFACE", "NAME", "FREQUENCY" }).Length > 0 || variables == 0 ||
                surfaceName == null || !_mesh.Surfaces.TryGetValue(surfaceName, out surface) || name == null ||
                NamedClass.CheckNameError(name, null) != null || step.HistoryOutputs.ContainsKey(name)) return false;
            //
            step.HistoryOutputs.Add(name, new SectionHistoryOutput(name, (SectionHistoryVariableEnum)variables, surface.Name,
                                                                   RegionTypeEnum.SurfaceName));
            KeepUnknownVariables(step, keywordLine, unknown);
            return true;
        }
        private string GetContactPairName(string masterName, string slaveName)
        {
            foreach (var entry in _contactPairs)
            {
                if (masterName == null && slaveName == null) return entry.Key;
                if (string.Equals(entry.Value.MasterRegionName, masterName, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(entry.Value.SlaveRegionName, slaveName, StringComparison.OrdinalIgnoreCase)) return entry.Key;
            }
            return null;
        }
        private void KeepUnknownVariables(Step step, InpKeywordLine keywordLine, List<string> unknown)
        {
            if (unknown.Count == 0) return;
            KeepKeyword(step, keywordLine.GetLineWithout("FREQUENCY") + Environment.NewLine + string.Join(", ", unknown));
        }
    }
}
