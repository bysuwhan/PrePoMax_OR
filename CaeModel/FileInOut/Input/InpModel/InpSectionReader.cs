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
using CaeMesh;
using CaeModel;
using CaeGlobals;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    // Reads the sections of a solver deck and the orientations of the shells and membranes. A section the model cannot hold is
    // not read and stays a user keyword together with its orientations.
    internal class InpSectionReader
    {
        // Variables                                                                                                                
        private const int MaxOrientedSections = 50;
        private const double DirectionTolerance = 1E-5;
        private static readonly HashSet<string> _sectionKeywords = new HashSet<string>
        {
            "*SOLIDSECTION", "*SHELLSECTION", "*MEMBRANESECTION"
        };
        private readonly FeMesh _mesh;
        private readonly bool _twoD;
        private readonly IDictionary<string, Material> _materials;
        private readonly IDictionary<string, Section> _sections;
        private readonly List<CalculixUserKeyword> _userKeywords;
        private readonly InpKeptElements _keptElements;
        private readonly bool _areOrientedSectionsRead;
        private readonly Dictionary<string, string[]> _orientations;
        private readonly Dictionary<string, CalculixUserKeyword> _orientationKeywords;
        private readonly Dictionary<string, string> _orientationSystemNames;
        private readonly HashSet<string> _readOrientationNames;
        private readonly HashSet<string> _keptOrientationNames;
        private readonly Dictionary<int, string> _elementOrientationNames;
        private readonly HashSet<int> _keptSectionElementIds;


        // Properties                                                                                                               
        public CaeGlobals.OrderedDictionary<string, CoordinateSystem> CoordinateSystems { get; }
        public CaeGlobals.OrderedDictionary<string, MaterialOrientation> MaterialOrientations { get; }


        // Constructors                                                                                                             
        public InpSectionReader(FeMesh mesh, bool twoD, IDictionary<string, Material> materials,
                                IDictionary<string, Section> sections, List<CalculixUserKeyword> userKeywords,
                                InpKeptElements keptElements, string[][] dataSets)
        {
            StringComparer sc = StringComparer.OrdinalIgnoreCase;
            _mesh = mesh;
            _twoD = twoD;
            _materials = materials;
            _sections = sections;
            _userKeywords = userKeywords;
            _keptElements = keptElements;
            _orientations = new Dictionary<string, string[]>(sc);
            _orientationKeywords = new Dictionary<string, CalculixUserKeyword>(sc);
            _orientationSystemNames = new Dictionary<string, string>(sc);
            _readOrientationNames = new HashSet<string>(sc);
            _keptOrientationNames = new HashSet<string>(sc);
            _elementOrientationNames = new Dictionary<int, string>();
            _keptSectionElementIds = new HashSet<int>();
            CoordinateSystems = new CaeGlobals.OrderedDictionary<string, CoordinateSystem>("Coordinate Systems", sc);
            MaterialOrientations = new CaeGlobals.OrderedDictionary<string, MaterialOrientation>("Material Orientations", sc);
            // An orientation of every element of a curved shell would fill the model with sections
            _areOrientedSectionsRead = dataSets.Select(dataSet => new InpKeywordLine(dataSet[0])).Count(
                line => _sectionKeywords.Contains(line.Keyword) && (line.Has("ORIENTATION") || line.Has("COMPOSITE"))) <=
                MaxOrientedSections;
        }


        // Methods                                                                                                                  
        public bool TryRead(string[] dataSet)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            if (keywordLine.Keyword == "*ORIENTATION") return ReadOrientation(keywordLine, dataSet);
            if (!_sectionKeywords.Contains(keywordLine.Keyword)) return false;
            //
            Section section = null;
            string reason = "";
            int[] elementIds = GetElementIds(keywordLine.Get("ELSET"));
            try
            {
                // The kept sections are written after the sections of the model, and the last section of an element counts
                if (_keptSectionElementIds.Count > 0 && elementIds.Any(_keptSectionElementIds.Contains))
                    reason = " (it follows a kept section of the same elements)";
                else if (keywordLine.Keyword == "*SOLIDSECTION") section = GetSolidSection(keywordLine, dataSet);
                else section = GetShellSection(keywordLine, dataSet);
            }
            catch (Exception ex)
            {
                reason = " (" + ex.Message + ")";
            }
            if (section != null)
            {
                _sections.Add(section.Name, section);
                return true;
            }
            _keptSectionElementIds.UnionWith(elementIds);
            _keptOrientationNames.UnionWith(GetOrientationNames(keywordLine, dataSet));
            InpFileReader.AddWarning("The section was kept as a user keyword" + reason + ": " + dataSet[0]);
            return false;
        }
        // The orientations used only by the sections of the model are written from the material orientations
        public void Finish()
        {
            foreach (CalculixUserKeyword userKeyword in _userKeywords)
            {
                foreach (string line in userKeyword.Data.Split('\n'))
                {
                    if (!line.StartsWith("*") || line.StartsWith("**")) continue;
                    string name = new InpKeywordLine(line).Get("ORIENTATION");
                    if (name != null) _keptOrientationNames.Add(name);
                }
            }
            foreach (string name in _readOrientationNames)
            {
                if (!_keptOrientationNames.Contains(name)) _userKeywords.Remove(_orientationKeywords[name]);
            }
        }
        private bool ReadOrientation(InpKeywordLine keywordLine, string[] dataSet)
        {
            string name = keywordLine.Get("NAME");
            if (name == null || _orientations.ContainsKey(name)) return false;
            //
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(dataSet.ToRows(dataSet.Length));
            userKeyword.Parent = "Model";
            _userKeywords.Add(userKeyword);
            _orientations.Add(name, dataSet);
            _orientationKeywords.Add(name, userKeyword);
            return true;
        }
        private static IEnumerable<string> GetOrientationNames(InpKeywordLine keywordLine, string[] dataSet)
        {
            List<string> names = new List<string>();
            if (keywordLine.Get("ORIENTATION") != null) names.Add(keywordLine.Get("ORIENTATION"));
            if (keywordLine.Has("COMPOSITE"))
                names.AddRange(dataSet.Skip(1).Select(InpKeywordLine.SplitDataLine).Where(fields => fields.Length > 3)
                                                                                   .Select(fields => fields[3]));
            return names;
        }
        // Sections
        private Section GetSolidSection(InpKeywordLine keywordLine, string[] dataSet)
        {
            // *Solid section, Elset=Eall, Material=S235
            // 2.5
            string regionName = keywordLine.Get("ELSET");
            if (keywordLine.Has("ORIENTATION") || keywordLine.Has("COMPOSITE") || keywordLine.Has("NODAL THICKNESS") ||
                IsKeptSet(regionName)) return null;
            //
            double thickness = 1;
            if (_twoD && dataSet.Length > 1)
            {
                string[] fields = InpKeywordLine.SplitDataLine(dataSet[1]);
                if (fields[0].Length > 0) thickness = InpKeywordLine.ParseDouble(fields[0]);
                if (thickness <= 0) thickness = 1;
            }
            return new SolidSection(GetSectionName(), keywordLine.Get("MATERIAL"), regionName, GetRegionType(regionName),
                                    thickness, _twoD);
        }
        private Section GetShellSection(InpKeywordLine keywordLine, string[] dataSet)
        {
            // *Shell section, Elset=S4R, Material=Material-1, Offset=0, Orientation=Or-1
            // 5
            // *Shell section, Elset=S8R, Composite
            // 0.25, , Ply, Or-1
            bool isMembrane = keywordLine.Keyword == "*MEMBRANESECTION";
            string regionName = keywordLine.Get("ELSET");
            if (keywordLine.Has("NODAL THICKNESS") || IsKeptSet(regionName)) return null;
            double offset = keywordLine.GetDouble("OFFSET") ?? 0;
            //
            if (keywordLine.Has("COMPOSITE"))
            {
                CompositeShellSection compositeSection = isMembrane ? null : GetCompositeSection(keywordLine, dataSet, regionName);
                compositeSection?.Offset.SetEquationFromValue(offset);
                return compositeSection;
            }
            //
            string materialName = keywordLine.Get("MATERIAL");
            string[] fields = dataSet.Length > 1 ? InpKeywordLine.SplitDataLine(dataSet[1]) : new string[] { "" };
            if (dataSet.Length != 2 || fields[0].Length == 0) throw new Exception("The thickness is missing.");
            double thickness = InpKeywordLine.ParseDouble(fields[0]);
            if (!IsOrientationFree(keywordLine.Get("ORIENTATION"), regionName)) return null;
            if (keywordLine.Has("ORIENTATION") && !ReadSectionOrientation(keywordLine.Get("ORIENTATION"), regionName)) return null;
            //
            string name = GetSectionName();
            if (isMembrane)
            {
                MembraneSection section = new MembraneSection(name, materialName, regionName, GetRegionType(regionName),
                                                              thickness, _twoD);
                section.Offset.SetEquationFromValue(offset);
                return section;
            }
            else
            {
                ShellSection section = new ShellSection(name, materialName, regionName, GetRegionType(regionName), thickness,
                                                        _twoD);
                section.Offset.SetEquationFromValue(offset);
                return section;
            }
        }
        private CompositeShellSection GetCompositeSection(InpKeywordLine keywordLine, string[] dataSet, string regionName)
        {
            // The layers of the model always start from an orientation
            if (!_areOrientedSectionsRead || keywordLine.Has("ORIENTATION") || dataSet.Length < 2) return null;
            FeElement[] elements = GetShellElements(regionName);
            if (elements == null) return null;
            //
            double[] globalAngles = null;
            double[] relativeAngles = null;
            List<string> orientationNames = new List<string>();
            string[][] rows = dataSet.Skip(1).Select(InpKeywordLine.SplitDataLine).ToArray();
            foreach (string[] fields in rows)
            {
                if (fields.Length < 3) return null;
                string orientationName = fields.Length > 3 && fields[3].Length > 0 ? fields[3] : null;
                if (orientationName == null && !IsIsotropic(fields[2])) return null;
                orientationNames.Add(orientationName);
            }
            // The angles of the layers must be the same at all elements
            string firstName = orientationNames.FirstOrDefault(name => name != null);
            foreach (FeElement element in elements)
            {
                double[] point;
                double[] normal;
                if (!MaterialOrientationCalculator.TryGetShellPointAndNormal(_mesh, element, out point, out normal)) return null;
                double[] globalAxis = MaterialOrientationCalculator.GetAxes(point, normal, null, MaterialOrientationAxisEnum.X, 0,
                                                                            out _)[0];
                double[] firstAxis = globalAxis;
                if (firstName != null && !TryGetAxis(firstName, normal, out firstAxis)) return null;
                //
                double[] elementGlobalAngles = new double[rows.Length];
                double[] elementRelativeAngles = new double[rows.Length];
                for (int i = 0; i < rows.Length; i++)
                {
                    double[] axis = firstAxis;
                    if (orientationNames[i] != null && !TryGetAxis(orientationNames[i], normal, out axis)) return null;
                    elementGlobalAngles[i] = GetAngleDeg(globalAxis, axis, normal);
                    elementRelativeAngles[i] = GetAngleDeg(firstAxis, axis, normal);
                }
                if (relativeAngles == null)
                {
                    globalAngles = elementGlobalAngles;
                    relativeAngles = elementRelativeAngles;
                }
                else if (!AreAnglesEqual(relativeAngles, elementRelativeAngles)) return null;
                if (globalAngles != null && !AreAnglesEqual(globalAngles, elementGlobalAngles)) globalAngles = null;
            }
            // The angles are measured from the global x axis when they are given in this way
            bool isGlobal = globalAngles != null && globalAngles.All(angle => Math.Abs(angle - Math.Round(angle, 3)) <= 1E-5);
            double[] angles = isGlobal ? globalAngles : relativeAngles;
            List<CompositeLayer> layers = new List<CompositeLayer>();
            for (int i = 0; i < rows.Length; i++)
            {
                double angle = angles[i];
                if (Math.Abs(angle - Math.Round(angle, 3)) <= 1E-5) angle = Math.Round(angle, 3);
                layers.Add(new CompositeLayer(rows[i][2], InpKeywordLine.ParseDouble(rows[i][0]), angle));
            }
            if (!IsOrientationFree(isGlobal ? null : firstName, regionName)) return null;
            if (!isGlobal) AddMaterialOrientation(firstName, regionName);
            _readOrientationNames.UnionWith(orientationNames.Where(name => name != null));
            return new CompositeShellSection(GetSectionName(), regionName, GetRegionType(regionName), layers, _twoD);
        }
        private string GetSectionName()
        {
            return _sections.GetNextNumberedKey("Section");
        }
        private bool IsKeptSet(string elementSetName)
        {
            return elementSetName == null ||
                   (_keptElements.TryGetSet(elementSetName, out _) && !_mesh.ElementSets.ContainsKey(elementSetName) &&
                    !_mesh.Parts.ContainsKey(elementSetName));
        }
        // The mesh does not hold an element set with the name and the elements of a part
        private RegionTypeEnum GetRegionType(string elementSetName)
        {
            return !_mesh.ElementSets.ContainsKey(elementSetName) && _mesh.Parts.ContainsKey(elementSetName) ?
                   RegionTypeEnum.PartName : RegionTypeEnum.ElementSetName;
        }
        private bool IsIsotropic(string materialName)
        {
            Material material;
            return _materials.TryGetValue(materialName, out material) && material.Properties.Any(property => property is Elastic) &&
                   !_userKeywords.Any(userKeyword => userKeyword.Parent == material);
        }
        // Orientations
        private int[] GetElementIds(string elementSetName)
        {
            BasePart part;
            FeElementSet elementSet;
            if (elementSetName == null) return new int[0];
            if (_mesh.ElementSets.TryGetValue(elementSetName, out elementSet)) return elementSet.Labels;
            return _mesh.Parts.TryGetValue(elementSetName, out part) ? part.Labels : new int[0];
        }
        // The material orientations of the model act on their elements in all sections
        private bool IsOrientationFree(string orientationName, string regionName)
        {
            string name;
            return _elementOrientationNames.Count == 0 ||
                   GetElementIds(regionName).All(id => !_elementOrientationNames.TryGetValue(id, out name) ||
                                                 string.Equals(name, orientationName, StringComparison.OrdinalIgnoreCase));
        }
        private FeElement[] GetShellElements(string elementSetName)
        {
            int[] elementIds = GetElementIds(elementSetName);
            return elementIds.Length == 0 ? null : elementIds.Select(id => _mesh.Elements[id]).ToArray();
        }
        private bool ReadSectionOrientation(string orientationName, string regionName)
        {
            FeElement[] elements = GetShellElements(regionName);
            if (!_areOrientedSectionsRead || orientationName == null || elements == null) return false;
            foreach (FeElement element in elements)
            {
                double[] normal;
                if (!MaterialOrientationCalculator.TryGetShellPointAndNormal(_mesh, element, out _, out normal) ||
                    !TryGetAxis(orientationName, normal, out _)) return false;
            }
            AddMaterialOrientation(orientationName, regionName);
            _readOrientationNames.Add(orientationName);
            return true;
        }
        // Returns the axes 1 and 2 of a rectangular system; the solver has other systems that depend on the position
        private bool TryGetAxes(string orientationName, out Vec3D axis1, out Vec3D axis2)
        {
            // *Orientation, Name=Or-1, System=Rectangular
            // 1, 0, 0, 0, 1, 0
            axis1 = null;
            axis2 = null;
            string[] dataSet;
            if (!_orientations.TryGetValue(orientationName, out dataSet) || dataSet.Length != 2) return false;
            //
            InpKeywordLine keywordLine = new InpKeywordLine(dataSet[0]);
            string system = keywordLine.GetUpper("SYSTEM") ?? "RECTANGULAR";
            string[] fields = InpKeywordLine.SplitDataLine(dataSet[1]);
            if (system != "RECTANGULAR" || keywordLine.GetOptionTextsExcept(new string[] { "NAME", "SYSTEM" }).Length > 0 ||
                fields.Length < 6 || fields.Take(6).Any(field => field.Length == 0)) return false;
            //
            double[] values = fields.Take(6).Select(InpKeywordLine.ParseDouble).ToArray();
            axis1 = new Vec3D(values.Take(3).ToArray());
            axis2 = new Vec3D(values.Skip(3).ToArray());
            if (axis1.Normalize() == 0) return false;
            axis2 = axis2 - Vec3D.DotProduct(axis1, axis2) * axis1;
            return axis2.Normalize() > 0;
        }
        // The model holds the material axes that lie in the shell and follow its normal
        private bool TryGetAxis(string orientationName, double[] normal, out double[] axis)
        {
            axis = null;
            Vec3D axis1;
            Vec3D axis2;
            if (!TryGetAxes(orientationName, out axis1, out axis2)) return false;
            if ((Vec3D.CrossProduct(axis1, axis2) - new Vec3D(normal)).Len > DirectionTolerance) return false;
            axis = axis1.Coor;
            return true;
        }
        private static double GetAngleDeg(double[] from, double[] to, double[] normal)
        {
            Vec3D a = new Vec3D(from);
            Vec3D b = new Vec3D(to);
            return Math.Atan2(Vec3D.DotProduct(Vec3D.CrossProduct(a, b), new Vec3D(normal)), Vec3D.DotProduct(a, b)) * 180 / Math.PI;
        }
        private static bool AreAnglesEqual(double[] angles1, double[] angles2)
        {
            for (int i = 0; i < angles1.Length; i++)
            {
                if (Math.Abs(Math.IEEERemainder(angles1[i] - angles2[i], 360)) > 1E-4) return false;
            }
            return true;
        }
        private void AddMaterialOrientation(string orientationName, string regionName)
        {
            string name = MaterialOrientations.GetNextNumberedKey("Material_orientation");
            MaterialOrientation orientation = new MaterialOrientation(name, regionName, GetRegionType(regionName));
            orientation.CoordinateSystemName = GetCoordinateSystemName(orientationName);
            MaterialOrientations.Add(name, orientation);
            foreach (int id in GetElementIds(regionName)) _elementOrientationNames[id] = orientationName;
        }
        private string GetCoordinateSystemName(string orientationName)
        {
            string name;
            if (_orientationSystemNames.TryGetValue(orientationName, out name)) return name;
            //
            Vec3D axis1;
            Vec3D axis2;
            TryGetAxes(orientationName, out axis1, out axis2);
            if ((axis1 - new Vec3D(1, 0, 0)).Len < 1E-12 && (axis2 - new Vec3D(0, 1, 0)).Len < 1E-12)
                name = CoordinateSystem.DefaultCoordinateSystemName;
            else
            {
                bool isNameValid = NamedClass.CheckNameError(orientationName, null) == null &&
                                   !string.Equals(orientationName, CoordinateSystem.DefaultCoordinateSystemName,
                                                  StringComparison.OrdinalIgnoreCase);
                name = isNameValid ? orientationName : CoordinateSystems.GetNextNumberedKey("Coordinate_system");
                CoordinateSystems.Add(name, GetCoordinateSystem(name, new double[3], axis1.Coor, axis2.Coor, _twoD));
            }
            _orientationSystemNames.Add(orientationName, name);
            return name;
        }
        public static CoordinateSystem GetCoordinateSystem(string name, double[] center, double[] axis1, double[] axis2, bool twoD)
        {
            CoordinateSystem coordinateSystem = new CoordinateSystem(name, twoD);
            coordinateSystem.X1.SetEquationFromValue(center[0]);
            coordinateSystem.Y1.SetEquationFromValue(center[1]);
            coordinateSystem.Z1.SetEquationFromValue(center[2]);
            coordinateSystem.X2.SetEquationFromValue(center[0] + axis1[0]);
            coordinateSystem.Y2.SetEquationFromValue(center[1] + axis1[1]);
            coordinateSystem.Z2.SetEquationFromValue(center[2] + axis1[2]);
            coordinateSystem.X3.SetEquationFromValue(center[0] + axis2[0]);
            coordinateSystem.Y3.SetEquationFromValue(center[1] + axis2[1]);
            coordinateSystem.Z3.SetEquationFromValue(center[2] + axis2[2]);
            return coordinateSystem;
        }
    }
}
