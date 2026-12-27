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
using CaeMesh;
using CaeModel;
using CaeGlobals;

namespace FileInOut.Input
{
    // Reads the constraints and the contact of a solver deck. A keyword without a counterpart in the model is not read.
    internal class InpInteractionReader
    {
        // Variables                                                                                                                
        // The options of the solver without a counterpart in the model, by keyword
        private static readonly Dictionary<string, string[]> _keptOptions = new Dictionary<string, string[]>
        {
            { "*RIGIDBODY", new string[] { "ELSET" } },
            { "*COUPLING", new string[] { "ORIENTATION" } },
            { "*TIE", new string[] { "MULTISTAGE", "FLUID PERIODIC", "FLUID CYCLIC" } },
            { "*CYCLICSYMMETRYMODEL", new string[] { } },
            { "*CONTACTPAIR", new string[] { } },
            { "*SURFACEBEHAVIOR", new string[] { } },
            { "*FRICTION", new string[] { } },
            { "*GAPCONDUCTANCE", new string[] { "USER" } }
        };
        private readonly FeMesh _mesh;
        private readonly bool _twoD;
        private readonly InpReferencePointReader _referencePointReader;
        private readonly IDictionary<string, Constraint> _constraints;
        private readonly IDictionary<string, SurfaceInteraction> _surfaceInteractions;
        private readonly IDictionary<string, ContactPair> _contactPairs;
        private readonly HashSet<string> _keptTieNames;


        // Constructors                                                                                                             
        public InpInteractionReader(FeMesh mesh, bool twoD, InpReferencePointReader referencePointReader,
                                    IDictionary<string, Constraint> constraints,
                                    IDictionary<string, SurfaceInteraction> surfaceInteractions,
                                    IDictionary<string, ContactPair> contactPairs)
        {
            _mesh = mesh;
            _twoD = twoD;
            _referencePointReader = referencePointReader;
            _constraints = constraints;
            _surfaceInteractions = surfaceInteractions;
            _contactPairs = contactPairs;
            _keptTieNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }


        // Methods                                                                                                                  
        // Reads one constraint or contact pair with all its keywords and moves the index to the last one of them
        public bool TryRead(string[][] dataSets, ref int dataSetId)
        {
            string[] dataSet = dataSets[dataSetId];
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            string keyword = keywordLine.Keyword;
            if (!_keptOptions.ContainsKey(keyword)) return false;
            //
            bool isRead = false;
            string reason = "";
            try
            {
                if (_keptOptions[keyword].Any(keywordLine.Has)) isRead = false;
                else if (keyword == "*RIGIDBODY") isRead = ReadRigidBody(keywordLine, dataSet);
                else if (keyword == "*COUPLING") isRead = ReadCoupling(keywordLine, dataSet, dataSets, ref dataSetId);
                else if (keyword == "*TIE") isRead = ReadTie(keywordLine, dataSet, dataSets);
                else if (keyword == "*CYCLICSYMMETRYMODEL") isRead = IsCyclicSymmetryRead(keywordLine);
                else if (keyword == "*CONTACTPAIR") isRead = ReadContactPair(keywordLine, dataSet);
            }
            catch (Exception ex)
            {
                reason = " (" + ex.Message + ")";
            }
            if (!isRead) InpFileReader.AddWarning("The keyword was kept as a user keyword" + reason + ": " + dataSet[0]);
            return isRead;
        }
        private static string[] GetDataFields(string[] dataSet)
        {
            // Only one line of data is expected
            string[] lines = dataSet.Skip(1).Where(line => line.Trim().Length > 0).ToArray();
            if (lines.Length != 1) return new string[0];
            return InpKeywordLine.SplitDataLine(lines[0]);
        }
        private static string GetName<T>(string name, IDictionary<string, T> items, string baseName)
        {
            if (name != null && NamedClass.CheckNameError(name, null) == null && !items.ContainsKey(name)) return name;
            return items.GetNextNumberedKey(baseName);
        }
        private bool TryGetSurfaces(string[] dataSet, out string slaveName, out string masterName)
        {
            slaveName = null;
            masterName = null;
            string[] fields = GetDataFields(dataSet);
            FeSurface slave;
            FeSurface master;
            if (fields.Length < 2 || fields.Skip(2).Any(field => field.Length > 0) ||
                !_mesh.Surfaces.TryGetValue(fields[0], out slave) || !_mesh.Surfaces.TryGetValue(fields[1], out master) ||
                slave == master) return false;
            slaveName = slave.Name;
            masterName = master.Name;
            return true;
        }
        // Constraints
        private bool ReadRigidBody(InpKeywordLine keywordLine, string[] dataSet)
        {
            // *Rigid body, Nset=Internal-1_Set, Ref node=57885, Rot node=57886
            FeNodeSet nodeSet;
            string nodeSetName = keywordLine.Get("NSET");
            if (dataSet.Length > 1 || nodeSetName == null || !keywordLine.Has("REF NODE") ||
                !_mesh.NodeSets.TryGetValue(nodeSetName, out nodeSet)) return false;
            //
            string referencePointName =
                _referencePointReader.GetReferencePointName(keywordLine.GetInt("REF NODE").Value, nodeSet.Labels);
            if (referencePointName == null) return false;
            //
            string name = _constraints.GetNextNumberedKey("Constraint");
            _constraints.Add(name, new RigidBody(name, referencePointName, nodeSet.Name, RegionTypeEnum.NodeSetName, _twoD));
            return true;
        }
        private bool ReadCoupling(InpKeywordLine keywordLine, string[] dataSet, string[][] dataSets, ref int dataSetId)
        {
            // *Coupling, Ref node=46, Surface=S_1, Constraint name=C1
            // *Kinematic
            // 1, 3
            FeSurface surface;
            string surfaceName = keywordLine.Get("SURFACE");
            if (dataSet.Length > 1 || surfaceName == null || !keywordLine.Has("REF NODE") || dataSetId + 1 >= dataSets.Length ||
                !_mesh.Surfaces.TryGetValue(surfaceName, out surface)) return false;
            //
            string[] typeDataSet = dataSets[dataSetId + 1];
            InpKeywordLine typeLine = new InpKeywordLine(typeDataSet[0]);
            bool isKinematic = typeLine.Keyword == "*KINEMATIC";
            if ((!isKinematic && typeLine.Keyword != "*DISTRIBUTING") ||
                typeLine.GetOptionTextsExcept(new string[0]).Length > 0) return false;
            //
            bool[] directions = new bool[6];
            foreach (string line in typeDataSet.Skip(1))
            {
                string[] fields = InpKeywordLine.SplitDataLine(line);
                int first = int.Parse(fields[0]);
                int last = fields.Length > 1 && fields[1].Length > 0 ? int.Parse(fields[1]) : first;
                if (first < 1 || last > (isKinematic ? 3 : 6) || last < first) return false;
                for (int i = first; i <= last; i++) directions[i - 1] = true;
            }
            if (!directions.Any(value => value) || (_twoD && directions.Skip(2).Take(3).Any(value => value))) return false;
            //
            int[] nodeIds = new int[0];
            FeNodeSet nodeSet;
            if (surface.Type == FeSurfaceType.Node && _mesh.NodeSets.TryGetValue(surface.CreatedFromNodeSetName, out nodeSet))
                nodeIds = nodeSet.Labels;
            string referencePointName =
                _referencePointReader.GetReferencePointName(keywordLine.GetInt("REF NODE").Value, nodeIds);
            if (referencePointName == null) return false;
            //
            string name = GetName(keywordLine.Get("CONSTRAINT NAME"), _constraints, "Constraint");
            if (isKinematic)
            {
                KinematicCoupling coupling = new KinematicCoupling(name, referencePointName, surface.Name,
                                                                   RegionTypeEnum.SurfaceName, _twoD);
                coupling.U1 = directions[0];
                coupling.U2 = directions[1];
                coupling.U3 = directions[2];
                _constraints.Add(name, coupling);
            }
            else
            {
                DistributingCoupling coupling = new DistributingCoupling(name, referencePointName, surface.Name,
                                                                         RegionTypeEnum.SurfaceName, _twoD);
                coupling.U1 = directions[0];
                coupling.U2 = directions[1];
                coupling.U3 = directions[2];
                coupling.UR1 = directions[3];
                coupling.UR2 = directions[4];
                coupling.UR3 = directions[5];
                _constraints.Add(name, coupling);
            }
            dataSetId++;
            return true;
        }
        private bool ReadTie(InpKeywordLine keywordLine, string[] dataSet, string[][] dataSets)
        {
            // *Tie, Name=Tie_1, Position tolerance=0.1, Adjust=No, Cyclic symmetry
            // Slave, Master
            string slaveName;
            string masterName;
            string tieName = keywordLine.Get("NAME");
            bool isRead = TryGetSurfaces(dataSet, out slaveName, out masterName);
            if (isRead)
            {
                double tolerance = keywordLine.GetDouble("POSITION TOLERANCE") ?? double.NaN;
                bool adjust = keywordLine.GetUpper("ADJUST") != "NO";
                if (keywordLine.Has("CYCLIC SYMMETRY"))
                    isRead = ReadCyclicSymmetry(tieName, tolerance, adjust, masterName, slaveName, dataSets);
                else
                {
                    string name = GetName(tieName, _constraints, "Constraint");
                    _constraints.Add(name, new Tie(name, tolerance, adjust, masterName, RegionTypeEnum.SurfaceName, slaveName,
                                                   RegionTypeEnum.SurfaceName, _twoD));
                }
            }
            if (!isRead && keywordLine.Has("CYCLIC SYMMETRY")) _keptTieNames.Add(tieName ?? "");
            return isRead;
        }
        private bool ReadCyclicSymmetry(string tieName, double tolerance, bool adjust, string masterName, string slaveName,
                                        string[][] dataSets)
        {
            // *Cyclic symmetry model, N=12, Tie=Cyc, Ngraph=3, Elset=Eall, Check=No
            // 0, 0, 0, 0, 0, 1
            string[][] symmetryDataSets = dataSets.Where(
                item => InpKeywordLine.Normalize(item[0].Split(',')[0]) == "*CYCLICSYMMETRYMODEL").ToArray();
            // Several cyclic symmetries form a multistage model
            if (symmetryDataSets.Length != 1 || _twoD) return false;
            InpKeywordLine keywordLine = new InpKeywordLine(symmetryDataSets[0][0]);
            string usedTieName = keywordLine.Get("TIE");
            if (tieName == null ||
                (usedTieName != null && !string.Equals(usedTieName, tieName, StringComparison.OrdinalIgnoreCase)) ||
                NamedClass.CheckNameError(tieName, null) != null || _constraints.ContainsKey(tieName)) return false;
            //
            string[] fields = GetDataFields(symmetryDataSets[0]);
            int numOfSectors = keywordLine.GetInt("N").Value;
            int numOfGraphSectors = keywordLine.GetInt("NGRAPH") ?? 1;
            if (fields.Length < 6) return false;
            double[] point = fields.Take(3).Select(InpKeywordLine.ParseDouble).ToArray();
            double[] direction = fields.Skip(3).Take(3).Select((field, i) => InpKeywordLine.ParseDouble(field) - point[i]).ToArray();
            //
            CyclicSymmetry cyclicSymmetry =
                new CyclicSymmetry(tieName, tolerance, adjust, numOfSectors, numOfGraphSectors,
                                   keywordLine.GetUpper("CHECK") != "NO", point, direction, masterName,
                                   RegionTypeEnum.SurfaceName, slaveName, RegionTypeEnum.SurfaceName, false);
            if (numOfGraphSectors > 1)
            {
                BasePart part;
                FeElementSet elementSet;
                string elementSetName = keywordLine.Get("ELSET");
                if (elementSetName == null) return false;
                if (_mesh.ElementSets.TryGetValue(elementSetName, out elementSet))
                {
                    cyclicSymmetry.RegionName = elementSet.Name;
                    cyclicSymmetry.RegionType = RegionTypeEnum.ElementSetName;
                }
                else if (_mesh.Parts.TryGetValue(elementSetName, out part))
                {
                    cyclicSymmetry.RegionName = part.Name;
                    cyclicSymmetry.RegionType = RegionTypeEnum.PartName;
                }
                else return false;
            }
            _constraints.Add(tieName, cyclicSymmetry);
            return true;
        }
        private bool IsCyclicSymmetryRead(InpKeywordLine keywordLine)
        {
            return _keptTieNames.Count == 0 && _constraints.Values.Any(constraint => constraint is CyclicSymmetry);
        }
        // Contact
        private bool ReadContactPair(InpKeywordLine keywordLine, string[] dataSet)
        {
            // *Contact pair, Interaction=SI, Type=Node to surface, Small sliding, Adjust=0.1
            // Slave, Master
            string slaveName;
            string masterName;
            SurfaceInteraction interaction;
            ContactPairMethod method;
            string interactionName = keywordLine.Get("INTERACTION");
            string type = keywordLine.GetUpper("TYPE");
            if (type == "NODETOSURFACE") method = ContactPairMethod.NodeToSurface;
            else if (type == "SURFACETOSURFACE") method = ContactPairMethod.SurfaceToSurface;
            else if (type == "MORTAR") method = ContactPairMethod.Mortar;
            else if (type == "MASSLESS") method = ContactPairMethod.Massless;
            else return false;
            //
            if (interactionName == null || !_surfaceInteractions.TryGetValue(interactionName, out interaction) ||
                !TryGetSurfaces(dataSet, out slaveName, out masterName)) return false;
            if (keywordLine.Has("SMALL SLIDING") && method != ContactPairMethod.NodeToSurface) return false;
            // The slave nodes to adjust can also be given by a node set
            double size = double.NaN;
            bool adjust = keywordLine.Has("ADJUST");
            if (adjust)
            {
                if (!double.TryParse(keywordLine.Get("ADJUST"), NumberStyles.Float, CultureInfo.InvariantCulture, out size) ||
                    size < 0) return false;
                if (size == 0) size = double.NaN;
            }
            //
            string name = _contactPairs.GetNextNumberedKey("Contact_pair");
            _contactPairs.Add(name, new ContactPair(name, interaction.Name, method, keywordLine.Has("SMALL SLIDING"), adjust, size,
                                                    masterName, RegionTypeEnum.SurfaceName, slaveName,
                                                    RegionTypeEnum.SurfaceName));
            return true;
        }
        public static bool TryReadProperty(SurfaceInteraction surfaceInteraction, string[] dataSet)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            string keyword = keywordLine.Keyword;
            if (!_keptOptions.ContainsKey(keyword) || _keptOptions[keyword].Any(keywordLine.Has)) return false;
            //
            SurfaceInteractionProperty property = null;
            try
            {
                double[][] rows = dataSet.Skip(1).Select(line => InpKeywordLine.SplitDataLine(line).Select(
                                  field => field.Length == 0 ? 0 : InpKeywordLine.ParseDouble(field)).ToArray()).ToArray();
                if (keyword == "*SURFACEBEHAVIOR") property = GetSurfaceBehavior(keywordLine.GetUpper("PRESSURE-OVERCLOSURE"), rows);
                else if (keyword == "*FRICTION")
                {
                    // *Friction
                    // 0.1, 5000
                    if (rows.Length == 1 && rows[0].Length <= 2)
                        property = new Friction(rows[0][0], rows[0].Length > 1 ? rows[0][1] : double.NaN);
                }
                else if (keyword == "*GAPCONDUCTANCE")
                {
                    // *Gap conductance
                    // Conductance, Pressure, Temperature
                    if (rows.Length > 0 && rows.All(row => row.Length <= 3))
                        property = new GapConductance(rows.Select(row => row.Concat(new double[3]).Take(3).ToArray()).ToArray());
                }
            }
            catch (Exception)
            {
                property = null;
            }
            if (property == null || surfaceInteraction.Properties.Any(item => item.GetType() == property.GetType())) return false;
            surfaceInteraction.AddProperty(property);
            return true;
        }
        private static SurfaceBehavior GetSurfaceBehavior(string type, double[][] rows)
        {
            // *Surface behavior, Pressure-overclosure=Linear
            // K, Sinf, C0
            SurfaceBehavior behavior = new SurfaceBehavior();
            if (type == "HARD" && rows.Length == 0) behavior.PressureOverclosureType = PressureOverclosureEnum.Hard;
            else if (type == "LINEAR" && rows.Length == 1 && rows[0].Length >= 2 && rows[0].Length <= 3)
            {
                behavior.PressureOverclosureType = PressureOverclosureEnum.Linear;
                behavior.K = rows[0][0];
                behavior.Sinf = rows[0][1];
                behavior.C0 = rows[0].Length > 2 ? rows[0][2] : double.NaN;
            }
            else if (type == "EXPONENTIAL" && rows.Length == 1 && rows[0].Length == 2)
            {
                behavior.PressureOverclosureType = PressureOverclosureEnum.Exponential;
                behavior.C0 = rows[0][0];
                behavior.P0 = rows[0][1];
            }
            else if (type == "TABULAR" && rows.Length > 1 && rows.All(row => row.Length == 2))
            {
                behavior.PressureOverclosureType = PressureOverclosureEnum.Tabular;
                behavior.PressureOverclosure = rows;
            }
            else if (type == "TIED" && rows.Length == 1 && rows[0].Length == 1)
            {
                behavior.PressureOverclosureType = PressureOverclosureEnum.Tied;
                behavior.K = rows[0][0];
            }
            else return null;
            return behavior;
        }
    }
}
