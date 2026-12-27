// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO;
using CaeMesh;
using CaeGlobals;
using CaeModel;
using FileInOut.Output.Calculix;

namespace FileInOut.Input
{
    [PmxType(3038)]
    static public class InpFileReader
    {
        // Variables                                                                                                                
        private delegate T RowReader<T>(ReadOnlySpan<char> line, InpLineReader rows);
        // Keep the supported element type names and their readers in one place so that exact and fallback matching
        // cannot get out of sync with element creation.
        private static readonly Dictionary<string, RowReader<FeElement>> _elementReaders =
            new Dictionary<string, RowReader<FeElement>>(StringComparer.Ordinal)
            {
                // Linear beam
                { "T3D2", GetLinearBeamElement },
                // Linear triangle
                { "S3", GetLinearTriangleElement },
                { "S3R", GetLinearTriangleElement },
                { "M3D3", GetLinearTriangleElement },
                { "CPS3", GetLinearTriangleElement },
                { "CPE3", GetLinearTriangleElement },
                { "CAX3", GetLinearTriangleElement },
                // Linear quadrilateral
                { "S4", GetLinearQuadrilateralElement },
                { "S4R", GetLinearQuadrilateralElement },
                { "M3D4", GetLinearQuadrilateralElement },
                { "M3D4R", GetLinearQuadrilateralElement },
                { "CPS4", GetLinearQuadrilateralElement },
                { "CPS4R", GetLinearQuadrilateralElement },
                { "CPE4", GetLinearQuadrilateralElement },
                { "CPE4R", GetLinearQuadrilateralElement },
                { "CAX4", GetLinearQuadrilateralElement },
                { "CAX4R", GetLinearQuadrilateralElement },
                // Linear tetrahedron
                { "C3D4", GetLinearTetraElement },
                { "DC3D4", GetLinearTetraElement },
                // Linear pyramid
                { "C3D5", GetLinearPyramidElement },
                { "C3D5I", GetLinearPyramidElement },
                { "C3D5R", GetLinearPyramidElement },
                // Linear wedge
                { "C3D6", GetLinearWedgeElement },
                { "DC3D6", GetLinearWedgeElement },
                // Linear hexahedron
                { "C3D8", GetLinearHexaElement },
                { "C3D8R", GetLinearHexaElement },
                { "C3D8I", GetLinearHexaElement },
                { "DC3D8", GetLinearHexaElement },
                // Parabolic beam
                { "T3D3", GetParabolicBeamElement },
                // Parabolic triangle
                { "S6", GetParabolicTriangleElement },
                { "M3D6", GetParabolicTriangleElement },
                { "CPS6", GetParabolicTriangleElement },
                { "CPE6", GetParabolicTriangleElement },
                { "CAX6", GetParabolicTriangleElement },
                // Parabolic quadrilateral
                { "S8", GetParabolicQuadrilateralElement },
                { "S8R", GetParabolicQuadrilateralElement },
                { "M3D8", GetParabolicQuadrilateralElement },
                { "M3D8R", GetParabolicQuadrilateralElement },
                { "CPS8", GetParabolicQuadrilateralElement },
                { "CPS8R", GetParabolicQuadrilateralElement },
                { "CPE8", GetParabolicQuadrilateralElement },
                { "CPE8R", GetParabolicQuadrilateralElement },
                { "CAX8", GetParabolicQuadrilateralElement },
                { "CAX8R", GetParabolicQuadrilateralElement },
                // Parabolic tetrahedron
                { "C3D10", GetParabolicTetraElement },
                { "C3D10T", GetParabolicTetraElement },
                { "DC3D10", GetParabolicTetraElement },
                // Parabolic wedge
                { "C3D15", GetParabolicWedgeElement },
                { "DC3D15", GetParabolicWedgeElement },
                // Parabolic pyramid
                { "C3D13", GetParabolicPyramidElement },
                { "C3D13I", GetParabolicPyramidElement },
                { "C3D13R", GetParabolicPyramidElement },
                // Parabolic hexahedron
                { "C3D20", GetParabolicHexaElement },
                { "C3D20R", GetParabolicHexaElement },
                { "DC3D20", GetParabolicHexaElement }
            };
        private const int MaxUserKeywords = 100;
        private static List<string> _errors;
        private static List<string> _warnings;
        private static string[] _splitterComma = new string[] { "," };
        private static string[] _splitterEqual = new string[] { "=" };
        private const string FieldSeparators = " ,\t";
        private static string[] _splitter = new string[] { " ", ",", "\t" };
        private static HashSet<string> _knownKeywords = new HashSet<string> { "*HEADING",
                                                                              "*INCLUDE",
                                                                              "*NODE",
                                                                              "*ELEMENT",
                                                                              "*NSET",
                                                                              "*ELSET",
                                                                              "*SURFACE",
                                                                              "*MATERIAL",
                                                                              "*DENSITY",
                                                                              "*ELASTIC",
                                                                              "*PLASTIC",
                                                                              "*STEP",
                                                                              "*STATIC",
                                                                              "*FREQUENCY",
                                                                              "*BUCKLE",
                                                                              "*HEAT TRANSFER",
                                                                              "*END STEP",
                                                                              "*BOUNDARY",
                                                                              "*CLOAD",
                                                                              "*DLOAD",
                                                                              "*NODE FILE",
                                                                              "*EL FILE",
                                                                              "*CONTACT FILE",
                                                                              "*NODE PRINT",
                                                                              "*EL PRINT",
                                                                              "*CONTACT PRINT"
        };
        private static HashSet<string> _materialKeywords = new HashSet<string> { "*CONDUCTIVITY",
                                                                                 "*CREEP",
                                                                                 "*CYCLIC HARDENING",
                                                                                 "*DAMPING",
                                                                                 "*DEFORMATION PLASTICITY",
                                                                                 "*DENSITY",
                                                                                 "*DEPVAR",
                                                                                 "*ELASTIC",
                                                                                 "*ELECTRICAL CONDUCTIVITY",
                                                                                 "*EXPANSION",
                                                                                 "*FLUID CONSTANTS",
                                                                                 "*HYPER ELASTIC",
                                                                                 "*HYPERFOAM",
                                                                                 "*MAGNETIC PERMEABILITY",
                                                                                 "*PLASTIC",

                                                                                 "*MOHR COULOMB",
                                                                                 "*MOHR COULOMB HARDENING",

                                                                                 "*SLIP WEAR",
                                                                                 "*SPECIFIC GAS CONSTANT",
                                                                                 "*SPECIFIC HEAT",
                                                                                 "*USER MATERIAL"
        };
        private static HashSet<string> _surfaceInteractionKeywords = new HashSet<string> { "*FRICTION",
                                                                                           "*GAPCONDUCTANCE",
                                                                                           "*GAPHEATGENERATION",
                                                                                           "*SURFACEBEHAVIOR"
        };

        private static readonly HashSet<string> _keywordsAfterMaterials = new HashSet<string>
        {
            "*BEAMGENERALSECTION", "*BEAMSECTION", "*BOUNDARY", "*CLEARANCE", "*CONSTRAINT", "*DASHPOT", "*DISTRIBUTINGCOUPLING",
            "*DISTRIBUTION", "*EQUATION", "*FLUIDSECTION", "*FRICTION", "*GAP", "*GAPCONDUCTANCE", "*GAPHEATGENERATION",
            "*INITIALCONDITIONS", "*MASS", "*MPC", "*NCOPY", "*NETWORKMPC", "*NODALTHICKNESS", "*NORMAL", "*ORIENTATION",
            "*PHYSICALCONSTANTS", "*PRE-TENSIONSECTION", "*RESTART", "*RIGIDBODY", "*SPRING", "*STEP", "*SUBMODEL",
            "*SURFACEBEHAVIOR", "*TIMEPOINTS", "*TRANSFORM", "*USERELEMENT", "*USERSECTION", "*VALUESATINFINITY"
        };
        // The options the reader takes over, by keyword; any other option of these keywords is reported as not imported
        private static readonly Dictionary<string, string[]> _readOptions = new Dictionary<string, string[]>
        {
            { "*NSET", new string[] { "NSET", "GENERATE" } },
            { "*ELSET", new string[] { "ELSET", "GENERATE" } },
            { "*SURFACE", new string[] { "NAME", "TYPE" } },
            { "*RIGID BODY", new string[] { "NSET", "ELSET", "REF NODE", "ROT NODE" } },
            { "*COUPLING", new string[] { "REF NODE", "SURFACE", "CONSTRAINT NAME", "ORIENTATION" } },
            { "*TIE", new string[] { "NAME", "POSITION TOLERANCE", "ADJUST", "CYCLIC SYMMETRY", "MULTISTAGE", "FLUID PERIODIC",
                                     "FLUID CYCLIC" } },
            { "*CYCLIC SYMMETRY MODEL", new string[] { "N", "NGRAPH", "TIE", "ELSET", "CHECK" } },
            { "*CONTACT PAIR", new string[] { "INTERACTION", "TYPE", "SMALL SLIDING", "ADJUST" } },
            { "*SURFACE BEHAVIOR", new string[] { "PRESSURE-OVERCLOSURE" } },
            { "*FRICTION", new string[] { } },
            { "*GAP CONDUCTANCE", new string[] { "USER" } },
            { "*MATERIAL", new string[] { "NAME" } },
            { "*DENSITY", new string[] { } },
            { "*SLIP WEAR", new string[] { } },
            { "*ELASTIC", new string[] { "TYPE" } },
            { "*PLASTIC", new string[] { "HARDENING" } },
            { "*EXPANSION", new string[] { "ZERO", "TYPE" } },
            { "*CONDUCTIVITY", new string[] { "TYPE" } },
            { "*SPECIFIC HEAT", new string[] { } },
            { "*SOLID SECTION", new string[] { "ELSET", "MATERIAL", "ORIENTATION", "COMPOSITE", "NODAL THICKNESS" } },
            { "*SHELL SECTION", new string[] { "ELSET", "MATERIAL", "OFFSET", "ORIENTATION", "COMPOSITE", "NODAL THICKNESS" } },
            { "*MEMBRANE SECTION", new string[] { "ELSET", "MATERIAL", "OFFSET", "ORIENTATION", "COMPOSITE",
                                                  "NODAL THICKNESS" } },
            { "*AMPLITUDE", new string[] { "NAME", "TIME", "SHIFTX", "SHIFTY" } },
            { "*SURFACE INTERACTION", new string[] { "NAME" } }
        };
        private static readonly HashSet<string> _meshKeywords = new HashSet<string> { "*HEADING", "*INCLUDE", "*NODE",
                                                                                      "*ELEMENT", "*END STEP" };

        // Callbacks                                                                                                                
        private static Action<string> WriteDataToOutputStatic;


        // Properties                                                                                                               
        static public List<string> Errors { get { return _errors; } }
        static public List<string> Warnings { get { return _warnings; } }


        // Methods                                                                                                                  
        static public void Read(string fileName, ElementsToImport elementsToImport, FeModel model,
                                Action<string> WriteDataToOutput,
                                out CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword> indexedUserKeywords,
                                bool onlyMaterials = false)
        {
            WriteDataToOutputStatic = WriteDataToOutput;
            _errors = new List<string>();
            _warnings = new List<string>();
            indexedUserKeywords = new CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword>("User Calculix keywords");
            //
            if (fileName != null && File.Exists(fileName))
            {
                string[] dataSet;
                int[] ids;
                string name;
                string keyword;
                Dictionary<int, FeNode> nodes = new Dictionary<int, FeNode>();
                Dictionary<int, FeElement> elements = new Dictionary<int, FeElement>();
                Dictionary<string, FeNodeSet> nodeSets = new Dictionary<string, FeNodeSet>();
                List<InpElementSet> inpElementTypeSets = new List<InpElementSet>();
                string[][] dataSets = ReadMeshData(fileName, true, nodes, elements, nodeSets, inpElementTypeSets);
                // Element sets are used to separate elements into parts
                FeMesh mesh = new FeMesh(nodes, elements, MeshRepresentation.Mesh, inpElementTypeSets);
                // Node sets from nodes keyword
                mesh.NodeSets.AddRange(nodeSets);
                // Element sets from element keywords
                int[] labels;
                foreach (var inpElementTypeSet in inpElementTypeSets)
                {
                    if (inpElementTypeSet.Name != null) // name is null when no elset is defined by *Element keyword
                    {
                        labels = inpElementTypeSet.ElementLabels.ToArray();
                        mesh.AddElementSet(new FeElementSet(inpElementTypeSet.Name, labels));
                        //mesh.AddNodeSetFromElementSet(inpElementTypeSet.Name);
                    }
                }
                //
                StringComparer sc = StringComparer.OrdinalIgnoreCase;
                //
                CaeGlobals.OrderedDictionary<string, FeReferencePoint> referencePoints
                    = new CaeGlobals.OrderedDictionary<string, FeReferencePoint>("Reference Points", sc);
                CaeGlobals.OrderedDictionary<string, Material> materials = new CaeGlobals.OrderedDictionary<string, Material>("Materials", sc);
                CaeGlobals.OrderedDictionary<string, Section> sections = new CaeGlobals.OrderedDictionary<string, Section>("Sections", sc);
                CaeGlobals.OrderedDictionary<string, Constraint> constraints = new CaeGlobals.OrderedDictionary<string, Constraint>("Constraints", sc);
                CaeGlobals.OrderedDictionary<string, SurfaceInteraction> surfaceInteractions =
                    new CaeGlobals.OrderedDictionary<string, SurfaceInteraction>("Surface Interactions", sc);
                CaeGlobals.OrderedDictionary<string, ContactPair> contactPairs =
                    new CaeGlobals.OrderedDictionary<string, ContactPair>("Contact Pairs", sc);
                CaeGlobals.OrderedDictionary<string, Amplitude> amplitudes = new CaeGlobals.OrderedDictionary<string, Amplitude>("Amplitudes", sc);
                CaeGlobals.OrderedDictionary<string, Step> steps = new CaeGlobals.OrderedDictionary<string, Step>("Steps", sc);
                CaeGlobals.OrderedDictionary<string, InitialCondition> initialConditions =
                    new CaeGlobals.OrderedDictionary<string, InitialCondition>("Initial Conditions", sc);
                List<CalculixUserKeyword> userKeywords = new List<CalculixUserKeyword>();
                //
                bool twoD = model.Properties.ModelSpace.IsTwoD();
                InpKeptElements keptElements = new InpKeptElements();
                InpReferencePointReader referencePointReader =
                    new InpReferencePointReader(mesh, twoD, referencePoints, dataSets);
                InpInteractionReader interactionReader =
                    new InpInteractionReader(mesh, twoD, referencePointReader, constraints, surfaceInteractions, contactPairs);
                InpSectionReader sectionReader =
                    new InpSectionReader(mesh, twoD, materials, sections, userKeywords, keptElements, dataSets);
                InpPointElementReader pointElementReader =
                    new InpPointElementReader(mesh, model.Properties.ModelSpace, referencePoints, keptElements, userKeywords);
                InpStepReader stepReader = new InpStepReader(model, mesh, materials, referencePoints, constraints, contactPairs,
                                                             amplitudes, steps, userKeywords,
                                                             Path.GetDirectoryName(Path.GetFullPath(fileName)));
                // The step reader checks the options of the keywords in the steps
                bool isInStep = false;
                bool isInMaterial = false;
                bool areMassesRead = false;
                List<string[]> lateConditions = new List<string[]>();
                foreach (string[] keywordDataSet in dataSets)
                {
                    string normalizedKeyword = InpKeywordLine.Normalize(keywordDataSet[0].Split(',')[0]);
                    if (normalizedKeyword == "*STEP") isInStep = true;
                    bool isRead = !onlyMaterials || IsMaterialKeyword(normalizedKeyword);
                    if (!isInStep && isRead) CheckReadOptions(keywordDataSet[0]);
                    if (normalizedKeyword == "*ENDSTEP") isInStep = false;
                }
                //
                for (int i = 0; i < dataSets.Length; i++)
                {
                    dataSet = dataSets[i];
                    keyword = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToUpper();
                    //
                    if (onlyMaterials && keyword != "*MATERIAL")
                    {
                        string materialKeyword = InpKeywordLine.Normalize(keyword);
                        if (_keywordsAfterMaterials.Contains(materialKeyword) || _knownKeywords.Contains(keyword) ||
                            _readOptions.ContainsKey(keyword)) isInMaterial = isInMaterial && IsMaterialKeyword(materialKeyword);
                        if (isInMaterial) AddWarning("The keyword of a material was not imported: " + dataSet[0]);
                        continue;
                    }
                    WriteDataToOutputStatic?.Invoke("Reading keyword line: " + dataSet[0]);
                    //
                    if (keyword == "*PART")
                    {
                        // Files created in Gmsh containing only one part can have a name
                        string newName = GetPartName(dataSet);
                        if (newName != null && mesh.Parts.Count == 1)
                        {
                            string oldName = mesh.Parts.Keys.First();
                            BasePart part = mesh.Parts[oldName];
                            part.Name = newName;
                            mesh.Parts.Replace(oldName, newName, part);
                        }
                    }
                    else if (keyword == "*ELEMENT" && dataSet.Length > 1)
                    {
                        // The rows are left only of the elements that are not supported
                        keptElements.AddElements(dataSet);
                        AddModelKeyword(dataSet, userKeywords);
                    }
                    else if (keyword == "*NSET")
                    {
                        GetNodeOrElementSet("NSET", dataSet, mesh, out name, out ids);
                        ids = GetExistingIds(dataSet, ids, mesh.Nodes);
                        if (NamedClass.CheckNameError(name, null) != null) AddError(NamedClass.CheckNameError(name, null));
                        else if (ids != null) mesh.AddNodeSet(new FeNodeSet(name, ids));
                    }
                    else if (keyword == "*ELSET")
                    {
                        GetNodeOrElementSet("ELSET", dataSet, mesh, out name, out ids, keptElements);
                        int numOfIds = ids == null ? 0 : ids.Length;
                        ids = keptElements.KeepSet(name, ids, userKeywords);
                        if (numOfIds > 0 && ids.Length == 0) continue;
                        ids = GetExistingIds(dataSet, ids, mesh.Elements);
                        if (NamedClass.CheckNameError(name, null) != null) AddError(NamedClass.CheckNameError(name, null));
                        else if (ids != null) mesh.AddElementSet(new FeElementSet(name, ids));
                    }
                    else if (keyword == "*SURFACE")
                    {
                        FeSurface surface = GetSurface(dataSet, mesh, twoD);
                        if (surface != null) mesh.AddSurface(surface);
                    }
                    else if (keyword == "*MATERIAL")
                    {
                        Material material = GetMaterial(dataSets, ref i, userKeywords);
                        if (material != null) materials.Add(material.Name, material);
                        isInMaterial = true;
                    }
                    else if (keyword == "*AMPLITUDE")
                    {
                        Amplitude amplitude = GetAmplitudeTabular(dataSet);
                        if (amplitude != null) amplitudes.Add(amplitude.Name, amplitude);
                    }
                    else if (keyword == "*SURFACE INTERACTION")
                    {
                        SurfaceInteraction surfaceInteraction = GetSurfaceInteraction(dataSets, ref i, userKeywords);
                        if (surfaceInteraction != null) surfaceInteractions.Add(surfaceInteraction.Name, surfaceInteraction);
                    }
                    else if (keyword == "*STEP")
                    {
                        try
                        {
                            ReadModelConditions(lateConditions, stepReader, initialConditions, userKeywords);
                            if (!areMassesRead)
                                stepReader.SetMassSectionNames(pointElementReader.ReadMasses(sections, dataSets.Skip(i)));
                            areMassesRead = true;
                            stepReader.ReadStep(dataSets, ref i);
                        }
                        catch (Exception ex)
                        {
                            AddError("Failed to import step (" + ex.Message + "): " + dataSet[0]);
                        }
                    }
                    else if (keyword == "*BOUNDARY" || InpKeywordLine.Normalize(keyword) == "*INITIALCONDITIONS")
                    {
                        lateConditions.Add(dataSet);
                        if (!lateConditions.Any(referencePointReader.AreNodesAwaited))
                            ReadModelConditions(lateConditions, stepReader, initialConditions, userKeywords);
                    }
                    else if (keyword == "*SUBMODEL") stepReader.AddSubmodel(dataSet);
                    else if (sectionReader.TryRead(dataSet) || interactionReader.TryRead(dataSets, ref i)) { }
                    else if (stepReader.ReadModelKeyword(dataSet, initialConditions)) { }
                    else if (!_knownKeywords.Contains(keyword))
                    {
                        // The type of a coupling belongs to it
                        string nextKeyword = i + 1 < dataSets.Length ?
                                             InpKeywordLine.Normalize(dataSets[i + 1][0].Split(',')[0]) : null;
                        if (keyword == "*COUPLING" && (nextKeyword == "*KINEMATIC" || nextKeyword == "*DISTRIBUTING"))
                            dataSet = dataSet.Concat(dataSets[++i]).ToArray();
                        AddModelKeyword(dataSet, userKeywords);
                    }
                    else if (!_meshKeywords.Contains(keyword))
                        AddWarning("The keyword was not imported at this place of the file: " + dataSet[0]);
                }
                ReadModelConditions(lateConditions, stepReader, initialConditions, userKeywords);
                InpModelUserKeywords modelUserKeywords = new InpModelUserKeywords(model);
                if (onlyMaterials)
                {
                    AddMaterials(model, materials);
                    indexedUserKeywords = GetIndexedUserKeywords(model, modelUserKeywords, userKeywords);
                    return;
                }
                stepReader.Finish();
                sectionReader.Finish();
                referencePointReader.RemoveNodes(userKeywords);
                //
                if (elementsToImport != ElementsToImport.All)
                {
                    if (!elementsToImport.HasFlag(ElementsToImport.Beam)) mesh.RemoveElementsByType<FeElement1D>();
                    if (!elementsToImport.HasFlag(ElementsToImport.Shell)) mesh.RemoveElementsByType<FeElement2D>();
                    if (!elementsToImport.HasFlag(ElementsToImport.Solid)) mesh.RemoveElementsByType<FeElement3D>();
                }
                //
                // Recognize the face and the edge types from the mesh
                mesh.DetectFaceTypes();
                mesh.DetectEdgeTypes();
                //
                foreach (var entry in stepReader.CoordinateSystems) sectionReader.CoordinateSystems.Add(entry.Key, entry.Value);
                InpUniqueNames uniqueNames = new InpUniqueNames();
                bool isAdded = model.Mesh != null && (model.Mesh.Nodes.Count > 0 || model.Mesh.ReferencePoints.Count > 0) &&
                               (userKeywords.Count > 0 || referencePoints.Count > 0);
                int[] nodeIds = isAdded ? mesh.Nodes.Keys.ToArray() : null;
                int[] elementIds = isAdded ? mesh.Elements.Keys.ToArray() : null;
                if (model.Mesh != null)
                {
                    uniqueNames.RenameMeshItems(model, mesh, referencePoints);
                    uniqueNames.RenameKeptItems(model, mesh, userKeywords);
                }
                uniqueNames.RenameModelItems(model, materials, sections, constraints, surfaceInteractions, contactPairs,
                                             amplitudes, steps);
                uniqueNames.RenameOrientationItems(model, sectionReader.CoordinateSystems, sectionReader.MaterialOrientations,
                                                   initialConditions, steps);
                //
                MoveIdsAboveKeptElements(model, mesh);
                model.ImportMesh(mesh, model.GetReservedPartNames(), false, false);
                Dictionary<int, int> newNodeIds = GetNewIds(nodeIds, mesh.Nodes.Keys);
                Dictionary<int, int> newElementIds = GetNewIds(elementIds, mesh.Elements.Keys);
                if (isAdded) referencePointReader.RenumberNodes(model.Mesh, newNodeIds);
                keptElements.RenumberNodes(newNodeIds);
                // Add model items
                foreach (var entry in referencePoints) model.Mesh.ReferencePoints.Add(entry.Key, entry.Value);
                foreach (var entry in sectionReader.CoordinateSystems) model.Mesh.CoordinateSystems.Add(entry.Key, entry.Value);
                foreach (var entry in sectionReader.MaterialOrientations) model.MaterialOrientations.Add(entry.Key, entry.Value);
                foreach (var entry in materials) model.Materials.Add(entry.Key, entry.Value);
                foreach (var entry in sections) model.Sections.Add(entry.Key, entry.Value);
                foreach (var entry in constraints) model.Constraints.Add(entry.Key, entry.Value);
                foreach (var entry in surfaceInteractions) model.SurfaceInteractions.Add(entry.Key, entry.Value);
                foreach (var entry in contactPairs) model.ContactPairs.Add(entry.Key, entry.Value);
                foreach (var entry in amplitudes) model.Amplitudes.Add(entry.Key, entry.Value);
                foreach (var entry in initialConditions) model.InitialConditions.Add(entry.Key, entry.Value);
                foreach (var entry in steps) model.StepCollection.AddStep(entry.Value, false);
                pointElementReader.ReadSprings(model);
                if (isAdded && keptElements.Count > 0)
                {
                    foreach (var entry in keptElements.GetNewIds(InpModelUserKeywords.GetElementIds(model)))
                        newElementIds[entry.Key] = entry.Value;
                }
                uniqueNames.RenameInUserKeywords(userKeywords, newNodeIds, newElementIds);
                foreach (CalculixUserKeyword userKeyword in userKeywords)
                {
                    if (new InpKeywordLine(userKeyword.FirstLine).Keyword == "*ELEMENT")
                        AddWarning("The elements have no counterpart in the model and were kept as a user keyword: " +
                                   userKeyword.FirstLine);
                }
                // Group user keywords
                StringBuilder sb;
                CalculixUserKeyword mergedKeyword;
                List<CalculixUserKeyword> keywordsGroup;
                Dictionary<(object, string), List<CalculixUserKeyword>> keywordLineKeywords =
                    new Dictionary<(object, string), List<CalculixUserKeyword>>();
                //
                if (userKeywords.Count > MaxUserKeywords)
                {
                    foreach (CalculixUserKeyword userKeyword in userKeywords)
                    {
                        (object, string) key = (userKeyword.Parent, userKeyword.FirstLine);
                        if (keywordLineKeywords.TryGetValue(key, out keywordsGroup)) keywordsGroup.Add(userKeyword);
                        else keywordLineKeywords.Add(key, new List<CalculixUserKeyword>() { userKeyword });
                    }
                    //
                    userKeywords = new List<CalculixUserKeyword>();
                    foreach (var entry in keywordLineKeywords)
                    {
                        sb = new StringBuilder();
                        foreach (CalculixUserKeyword userKeyword in entry.Value)
                        {
                            sb.Append(userKeyword.GetKeywordString());
                        }
                        mergedKeyword = new CalculixUserKeyword(sb.ToString());
                        mergedKeyword.Parent = entry.Value.First().Parent;
                        userKeywords.Add(mergedKeyword);
                    }
                    if (userKeywords.Count > MaxUserKeywords) userKeywords = MergeNeighbours(userKeywords);
                }
                indexedUserKeywords = GetIndexedUserKeywords(model, modelUserKeywords, userKeywords);
            }
        }
        // The conditions keep their order, because a later one replaces an earlier one
        private static void ReadModelConditions(List<string[]> dataSets, InpStepReader stepReader,
                                                IDictionary<string, InitialCondition> initialConditions,
                                                List<CalculixUserKeyword> userKeywords)
        {
            foreach (string[] dataSet in dataSets)
            {
                if (InpKeywordLine.Normalize(dataSet[0].Split(',')[0]) == "*BOUNDARY") stepReader.ReadModelBoundary(dataSet);
                else if (!stepReader.ReadModelKeyword(dataSet, initialConditions)) AddModelKeyword(dataSet, userKeywords);
            }
            dataSets.Clear();
        }
        private static CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword> GetIndexedUserKeywords(
            FeModel model, InpModelUserKeywords modelUserKeywords, List<CalculixUserKeyword> userKeywords)
        {
            int[] indices;
            Stack<int> indexStack = new Stack<int>();
            List<CalculixKeyword> keywords = InpModelUserKeywords.GetKeywords(model);
            CaeGlobals.OrderedDictionary<int[], CalculixUserKeyword> indexedUserKeywords = modelUserKeywords.AddTo(keywords);
            //
            foreach (CalculixUserKeyword userKeyword in userKeywords)
            {
                indexStack.Clear();
                indices = keywords == null ? null : GetKeywordIndices(userKeyword, keywords, indexStack);
                // A model keyword is placed before the first step, or at the end of a file without steps
                if (indices == null && keywords != null && userKeyword.Parent is string)
                {
                    userKeyword.Parent = null;
                    indices = new int[] { keywords.Count };
                }
                if (indices != null)
                {
                    Output.CalculixFileWriter.AddUserKeywordByIndices(keywords, indices, userKeyword);
                    indexedUserKeywords.Add(indices, userKeyword);
                }
                else AddWarning("The keyword was not imported: " + userKeyword.FirstLine);
            }
            return indexedUserKeywords;
        }
        private static void AddMaterials(FeModel model, IDictionary<string, Material> materials)
        {
            foreach (var entry in materials)
            {
                string name = entry.Key;
                if (model.Materials.ContainsKey(name))
                {
                    name += "_Imported";
                    if (model.Materials.ContainsKey(name)) name = model.Materials.GetNextNumberedKey(name);
                }
                entry.Value.Name = name;
                model.Materials.Add(name, entry.Value);
            }
        }
        private static bool IsMaterialKeyword(string normalizedKeyword)
        {
            return normalizedKeyword == "*MATERIAL" ||
                   _materialKeywords.Any(keyword => InpKeywordLine.Normalize(keyword) == normalizedKeyword);
        }
        static public FeMesh ReadMesh(string fileName, ElementsToImport elementsToImport, bool convertToSecondOrder)
        {
            return ReadMesh(fileName, elementsToImport, convertToSecondOrder, null, null);
        }
        static public FeMesh ReadMesh(string fileName, ElementsToImport elementsToImport, bool convertToSecondOrder,
                                      FeMesh geometryMesh, BasePart geometryPart)
        {
            _errors = new List<string>();
            _warnings = new List<string>();
            if (fileName != null && File.Exists(fileName))
            {
                Dictionary<int, FeNode> nodes = new Dictionary<int, FeNode>();
                Dictionary<int, FeElement> elements = new Dictionary<int, FeElement>();
                Dictionary<string, FeNodeSet> nodeSets = new Dictionary<string, FeNodeSet>();
                List<InpElementSet> inpElementTypeSets = new List<InpElementSet>();
                ReadMeshData(fileName, false, nodes, elements, nodeSets, inpElementTypeSets);
                // Geometry: itemId, allNodeIds
                Dictionary<int, HashSet<int>> surfaceIdNodeIds = new Dictionary<int, HashSet<int>>();
                Dictionary<int, HashSet<int>> edgeIdNodeIds = new Dictionary<int, HashSet<int>>();
                HashSet<int> vertexNodeIds = new HashSet<int>();
                GetVertexEdgeSurfaceNodeIds(inpElementTypeSets, elements,
                                            out vertexNodeIds, out edgeIdNodeIds, out surfaceIdNodeIds);
                //
                MergeEdgeElements(elements);
                //
                FeMesh mesh;
                if (elementsToImport == ElementsToImport.Solid) // split into parts
                    mesh = new FeMesh(nodes, elements, MeshRepresentation.Mesh, inpElementTypeSets);
                else //if (elementsToImport == ElementsToImport.Shell) // do not split
                    mesh = new FeMesh(nodes, elements, MeshRepresentation.Mesh);
                //else throw new NotSupportedException();
                // Node sets from nodes keyword
                mesh.NodeSets.AddRange(nodeSets);
                //
                mesh.ConvertLineFeElementsToEdges(vertexNodeIds, true);
                //
                mesh.RenumberVisualizationSurfaces(surfaceIdNodeIds);
                mesh.RenumberVisualizationEdges(edgeIdNodeIds);
                //
                if (elementsToImport != ElementsToImport.All)
                {
                    if (!elementsToImport.HasFlag(ElementsToImport.Beam)) mesh.RemoveElementsByType<FeElement1D>();
                    if (!elementsToImport.HasFlag(ElementsToImport.Shell)) mesh.RemoveElementsByType<FeElement2D>();
                    if (!elementsToImport.HasFlag(ElementsToImport.Solid)) mesh.RemoveElementsByType<FeElement3D>();
                }
                //
                if (elementsToImport.HasFlag(ElementsToImport.Shell))
                    mesh.FixShellPartOrientation(geometryMesh, geometryPart);
                //
                // Recognize the face and the edge types from the mesh
                mesh.DetectFaceTypes();
                mesh.DetectEdgeTypes();
                //
                if (_errors.Count == 0) return mesh;
                else return null;
            }
            return null;
        }
        static private void GetVertexEdgeSurfaceNodeIds(List<InpElementSet> inpElementTypeSets, Dictionary<int, FeElement> elements,
                                                        out HashSet<int> vertexNodeIds,
                                                        out Dictionary<int, HashSet<int>> edgeIdNodeIds,
                                                        out Dictionary<int, HashSet<int>> surfaceIdNodeIds)
        {
            string name;
            HashSet<int> nodeIds;
            int mainNodeCount;
            int[] mainNodeIds;
            FeElement element;
            vertexNodeIds = new HashSet<int>();
            edgeIdNodeIds = new Dictionary<int, HashSet<int>>();
            surfaceIdNodeIds = new Dictionary<int, HashSet<int>>();
            //
            foreach (var inpElementSet in inpElementTypeSets)
            {
                name = inpElementSet.Name.ToUpper().Substring(0, 4);
                if (name == "LINE")
                {
                    nodeIds = new HashSet<int>();
                    foreach (int elementId in inpElementSet.ElementLabels) nodeIds.UnionWith(elements[elementId].NodeIds);
                    edgeIdNodeIds.Add(edgeIdNodeIds.Count, nodeIds);
                }
                else if (name == "SURF")
                {
                    nodeIds = new HashSet<int>();
                    foreach (int elementId in inpElementSet.ElementLabels)
                    {
                        element = elements[elementId];
                        // Get only main nodes for the surface recognition
                        if (element.NodeIds.Length > 4) mainNodeCount = element.NodeIds.Length / 2;
                        else mainNodeCount = element.NodeIds.Length;
                        //
                        mainNodeIds = new int[mainNodeCount];
                        Array.Copy(element.NodeIds, 0, mainNodeIds, 0, mainNodeCount);
                        nodeIds.UnionWith(mainNodeIds);
                    }
                    surfaceIdNodeIds.Add(surfaceIdNodeIds.Count, nodeIds);
                }
            }
            //
            Dictionary<int, int> nodeIdCount = new Dictionary<int, int>();
            foreach (var entry in edgeIdNodeIds)
            {
                foreach (var nodeId in entry.Value)
                {
                    if (nodeIdCount.ContainsKey(nodeId)) nodeIdCount[nodeId]++;
                    else nodeIdCount.Add(nodeId, 1);
                }
            }
            //
            foreach (var entry in nodeIdCount)
            {
                if (entry.Value > 1) vertexNodeIds.Add(entry.Key);
            }
        }

        static public void ReadCel(string fileName,
                                   out Dictionary<int, FeElement> uniqueElements,
                                   out Dictionary<string, FeElementSet> elementSets)
        {
            _errors = new List<string>();
            _warnings = new List<string>();
            uniqueElements = null;
            elementSets = null;
            //
            if (fileName != null && File.Exists(fileName))
            {
                string[] lines = Tools.ReadAllLines(fileName);
                //
                string[] dataSet;
                string[][] dataSets = GetDataSets(lines);
                //
                Dictionary<int, FeElement> elements = new Dictionary<int, FeElement>();
                //
                string keyword;
                List<InpElementSet> inpElementTypeSets = new List<InpElementSet>();
                // Elements
                for (int i = 0; i < dataSets.Length; i++)
                {
                    dataSet = dataSets[i];
                    keyword = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToUpper();
                    //
                    if (keyword == "*ELEMENT") // elements
                    {
                        //if (elements.Count >= 1) continue;
                        AddElements(dataSet[0], new InpLineReader(dataSet), elements, inpElementTypeSets);
                    }
                }
                // Remove duplicate elements
                RemoveDuplicateElements(elements, inpElementTypeSets, out uniqueElements, out elementSets);
            }
        }

        static public void ReadNam(string fileName, out string[] nodeSetNames, out int[][] nodeIds)
        {
            nodeSetNames = null;
            nodeIds = null;
            List<string> nodeSetNamesList = new List<string>();
            List<int[]> nodeIdsLists = new List<int[]>();
            _errors = new List<string>();
            _warnings = new List<string>();
            //
            if (fileName != null && File.Exists(fileName))
            {
                string[] lines = Tools.ReadAllLines(fileName, true);
                //
                string[] dataSet;
                string[][] dataSets = GetDataSets(lines);
                //
                int[] ids;
                string name;
                string keyword;
                FeMesh mesh = new FeMesh(MeshRepresentation.Results);
                //
                for (int i = 0; i < dataSets.Length; i++)
                {
                    dataSet = dataSets[i];
                    keyword = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToUpper();
                    //
                    if (keyword == "*NSET")
                    {
                        GetNodeOrElementSet("NSET", dataSet, mesh, out name, out ids);
                        if (NamedClass.CheckNameError(name, null) != null) AddError(NamedClass.CheckNameError(name, null));
                        else if (ids != null)
                        {
                            nodeSetNamesList.Add(name);
                            nodeIdsLists.Add(ids);
                        }
                    }
                }
            }
            //
            nodeSetNames = nodeSetNamesList.ToArray();
            nodeIds = nodeIdsLists.ToArray();
        }
        private static void RemoveDuplicateElements(Dictionary<int, FeElement> elements,
                                                    List<InpElementSet> inpElementTypeSets,
                                                    out Dictionary<int, FeElement> uniqueElements,
                                                    out Dictionary<string, FeElementSet> elementSets)
        {
            uniqueElements = new Dictionary<int, FeElement>();
            elementSets = new Dictionary<string, FeElementSet>();
            //
            CompareIntArray comparer = new CompareIntArray();
            HashSet<int[]> elementNodeLabels = new HashSet<int[]>(comparer);
            FeElement element;
            List<int> labels = new List<int>();
            FeElementSet elementSet;
            int newId = int.MaxValue;
            //
            foreach (var entry in elements)
            {
                if (entry.Value.Id < newId) newId = entry.Value.Id;
            }
            //
            foreach (var inpElementSet in inpElementTypeSets)
            {
                labels.Clear();
                elementNodeLabels.Clear();
                //
                foreach (var elementId in inpElementSet.ElementLabels)
                {
                    element = elements[elementId];
                    if (!elementNodeLabels.Contains(element.NodeIds))
                    {
                        element.Id = newId;
                        uniqueElements.Add(element.Id, element);
                        labels.Add(element.Id);
                        elementNodeLabels.Add(element.NodeIds);
                        newId++;
                    }
                }
                elementSet = new FeElementSet(inpElementSet.Name, labels.ToArray());
                elementSets.Add(elementSet.Name, elementSet);
            }
        }
        private static string[][] ReadMeshData(string fileName, bool readModel, Dictionary<int, FeNode> nodes,
                                               Dictionary<int, FeElement> elements, Dictionary<string, FeNodeSet> nodeSets,
                                               List<InpElementSet> elementSets)
        {
            if (!Tools.WaitForFileToUnlock(fileName, 5000)) throw new IOException("Unable to read " + fileName);
            using (FileStream file = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                List<int> counts = CountBlockRows(file);
                return ReadBlocks(file, counts, readModel, nodes, elements, nodeSets, elementSets);
            }
        }
        // The solver takes the quotes for a part of the name, so all uses of the name have them
        private static string RemoveQuotes(string line)
        {
            if (line.IndexOf('"') < 0) return line;
            string[] parts = line.Split('"');
            for (int i = 1; i < parts.Length; i += 2)
            {
                string option = InpKeywordLine.Normalize(parts[i - 1]);
                if (line[0] == '*' && (option.EndsWith(",INPUT=") || option.EndsWith(",FILE="))) parts[i] = '"' + parts[i] + '"';
                // The names of the model have no spaces
                else parts[i] = parts[i].Trim().Replace(' ', '_');
            }
            return string.Concat(parts);
        }
        private static List<int> CountBlockRows(FileStream file)
        {
            // Size the mesh dictionaries without keeping the numeric text in memory.
            using StreamReader input = new StreamReader(file, Encoding.UTF8, true, 65536, true);
            using InpLineReader reader = new InpLineReader(input, file.Name, _errors);
            List<int> counts = new List<int>();
            int count = -1;
            ReadOnlySpan<char> line;
            while (!(line = reader.ReadLine()).IsEmpty)
            {
                if (line.Length > 1 && line[0] == '*')
                {
                    if (count >= 0) counts.Add(count);
                    count = 0;
                }
                else if (count >= 0) count++;
            }
            if (count >= 0) counts.Add(count);
            return counts;
        }
        private static string[][] ReadBlocks(FileStream file, List<int> counts, bool readModel, Dictionary<int, FeNode> nodes,
                                             Dictionary<int, FeElement> elements, Dictionary<string, FeNodeSet> nodeSets,
                                             List<InpElementSet> elementSets)
        {
            if (counts.Count == 0) return Array.Empty<string[]>();
            file.Position = 0;
            using StreamReader stream = new StreamReader(file, Encoding.UTF8, true, 65536);
            using InpLineReader rows = new InpLineReader(stream, file.Name, null);
            string[][] dataSets = readModel ? new string[counts.Count][] : Array.Empty<string[]>();
            for (int i = 0; i < counts.Count; i++)
            {
                ReadOnlySpan<char> line = rows.ReadLine();
                if (i == 0)
                {
                    while (!line.IsEmpty && (line.Length < 2 || line[0] != '*')) line = rows.ReadLine();
                }
                if (line.Length < 2 || line[0] != '*') throw new InvalidDataException("The INP file changed while reading.");
                string header = RemoveQuotes(line.ToString());
                bool isText = header.StartsWith("*INCLUDE", StringComparison.OrdinalIgnoreCase) ||
                              header.StartsWith("*HEADING", StringComparison.OrdinalIgnoreCase);
                if (isText) header = line.ToString();
                rows.BeginBlock(counts[i]);
                bool meshBlock = ReadMeshBlock(header, rows, readModel, nodes, elements, nodeSets, elementSets);
                // Keep headers for the model's second pass, but only retain rows it still needs.
                if (readModel)
                {
                    string[] block = new string[meshBlock ? 1 : counts[i] + 1];
                    block[0] = header;
                    for (int j = 1; j < block.Length; j++)
                    {
                        string row = rows.ReadRow().ToString();
                        block[j] = isText ? row : RemoveQuotes(row);
                    }
                    dataSets[i] = block;
                }
                // Drain ignored blocks and any unread rows following an element error.
                while (rows.Remaining > 0) rows.ReadRow();
            }
            if (!rows.ReadLine().IsEmpty) throw new InvalidDataException("The INP file changed while reading.");
            return dataSets;
        }
        // The mesh of the model does not know the elements kept in the user keywords, and would give their ids away
        private static void MoveIdsAboveKeptElements(FeModel model, FeMesh mesh)
        {
            if (model.Mesh == null || mesh.Elements.Count == 0) return;
            HashSet<int> keptIds = InpModelUserKeywords.GetKeptElementIds(model);
            if (keptIds.Count == 0) return;
            //
            HashSet<int> pointNodeIds = model.Mesh.GetReferencePointNodeIds();
            bool areNodesUsed = mesh.Nodes.Keys.Any(id => model.Mesh.Nodes.ContainsKey(id) || pointNodeIds.Contains(id));
            bool areElementsUsed = mesh.Elements.Keys.Any(id => model.Mesh.Elements.ContainsKey(id) || keptIds.Contains(id));
            if (!areNodesUsed && !areElementsUsed) return;
            // The mesh is not renumbered again when it has no ids of the model
            if (areNodesUsed) mesh.RenumberNodes(model.Mesh.GetMaxNodeIdWithReferencePoints() + 1);
            mesh.RenumberElements(InpModelUserKeywords.GetElementIds(model).Max() + 1);
        }
        private static Dictionary<int, int> GetNewIds(int[] ids, IEnumerable<int> newIds)
        {
            // The renumbering keeps the order
            if (ids == null || ids.SequenceEqual(newIds)) return new Dictionary<int, int>();
            return ids.Zip(newIds, (id, newId) => (id, newId)).ToDictionary(pair => pair.id, pair => pair.newId);
        }
        private static bool ReadMeshBlock(string header, InpLineReader rows, bool readModel, Dictionary<int, FeNode> nodes,
                                          Dictionary<int, FeElement> elements, Dictionary<string, FeNodeSet> nodeSets,
                                          List<InpElementSet> elementSets)
        {
            string keyword = header.Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToUpper();
            if (keyword != "*NODE" && keyword != "*ELEMENT") return false;
            if (readModel && keyword == "*ELEMENT" && !IsElementTypeSupported(header)) return false;
            if (readModel) WriteDataToOutputStatic?.Invoke("Reading keyword line: " + header);
            if (keyword == "*NODE") AddNodes(header, rows, nodes, nodeSets);
            else AddElements(header, rows, elements, elementSets);
            return true;
        }
        private static string[][] GetDataSets(string[] lines)
        {
            List<string[]> dataSets = new List<string[]>();
            // Compact each block in the input buffer so comments and blank lines need no temporary list.
            int start = -1;
            int count = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length == 0) continue;
                if (line.Length > 1 && line[0] == '*')
                {
                    if (line[1] == '*') continue;
                    if (start >= 0) dataSets.Add(lines.AsSpan(start, count).ToArray());
                    start = i;
                    count = 0;
                }
                if (start < 0) continue;
                if (start + count != i) lines[start + count] = line;
                count++;
            }
            if (start >= 0) dataSets.Add(lines.AsSpan(start, count).ToArray());
            return dataSets.ToArray();
        }
        //
        private static void AddModelKeyword(string[] dataSet, List<CalculixUserKeyword> userKeywords)
        {
            CalculixUserKeyword userKeyword = new CalculixUserKeyword(dataSet.ToRows(dataSet.Length));
            userKeyword.Parent = "Model";
            userKeywords.Add(userKeyword);
        }
        private static List<CalculixUserKeyword> MergeNeighbours(List<CalculixUserKeyword> userKeywords)
        {
            List<CalculixUserKeyword> mergedKeywords = new List<CalculixUserKeyword>();
            for (int i = 0; i < userKeywords.Count; i++)
            {
                StringBuilder sb = new StringBuilder(userKeywords[i].Data.TrimEnd());
                CalculixUserKeyword mergedKeyword = userKeywords[i];
                while (i + 1 < userKeywords.Count && userKeywords[i + 1].Parent == mergedKeyword.Parent)
                    sb.AppendLine().Append(userKeywords[++i].Data.TrimEnd());
                mergedKeyword.Data = sb.ToString();
                mergedKeywords.Add(mergedKeyword);
            }
            return mergedKeywords;
        }
        private static int[] GetKeywordIndices(CalculixUserKeyword userKeyword, List<CalculixKeyword> calculixKeywords,
                                               Stack<int> stackIndices)
        {
            int i = 0;
            int count;
            int[] indices;
            foreach (var keyword in calculixKeywords)
            {
                stackIndices.Push(i);
                //
                if (userKeyword.Parent is string && keyword is CalStepHeader)
                {
                    userKeyword.Parent = null;
                    while (stackIndices.Peek() == 0) stackIndices.Pop();
                    return stackIndices.ToArray().Reverse().ToArray();
                }
                else if ((keyword is CalMaterial calMat && calMat.GetBase == userKeyword.Parent) ||
                         (keyword is CalSurfaceInteraction calSI && calSI.GetBase == userKeyword.Parent))
                {
                    userKeyword.Parent = null;
                    count = keyword.Keywords.Count();
                    stackIndices.Push(count);
                    return stackIndices.ToArray().Reverse().ToArray();
                }
                else if (keyword is CalStepHeader calS && calS.GetBase == userKeyword.Parent)
                {
                    userKeyword.Parent = null;
                    count = keyword.Keywords.Count();
                    stackIndices.Push(count - 1);   // Last one in *End step
                    return stackIndices.ToArray().Reverse().ToArray();
                }
                else if (userKeyword.Parent is InpBeforeBoundaries before && keyword is CalStepHeader header &&
                         header.GetBase == before.Step)
                {
                    userKeyword.Parent = null;
                    stackIndices.Push(keyword.Keywords.FindIndex(item => item is CalTitle title &&
                                                                         title.Title == "Boundary conditions"));
                    return stackIndices.ToArray().Reverse().ToArray();
                }
                else if (userKeyword.Parent is InpAfterStep afterStep && keyword is CalTitle && keyword.Keywords.Count > 0 &&
                         keyword.Keywords[0] is CalStepHeader previousStep && previousStep.GetBase == afterStep.Step)
                {
                    userKeyword.Parent = null;
                    stackIndices.Pop();
                    count = i + 1;
                    while (count < calculixKeywords.Count && calculixKeywords[count] is CalculixUserKeyword) count++;
                    stackIndices.Push(count);
                    return stackIndices.ToArray().Reverse().ToArray();
                }
                else
                {
                    indices = GetKeywordIndices(userKeyword, keyword.Keywords, stackIndices);
                    if (indices != null) return indices;
                }
                //
                stackIndices.Pop();
                i++;
            }
            return null;
        }

        //
        private static FeNode ReadNode(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // A fifth field distinguishes extra input from a three-coordinate record.
            Span<Range> fields = stackalloc Range[5];
            int count = line.SplitAny(fields, FieldSeparators, StringSplitOptions.RemoveEmptyEntries);
            ReadOnlySpan<Range> values = fields.Slice(0, count);
            int id = int.Parse(line[values[0]]);
            // The solver takes a missing coordinate as zero
            double x = count > 1 ? double.Parse(line[values[1]]) : 0;
            double y = count > 2 ? double.Parse(line[values[2]]) : 0;
            double z = count == 4 ? double.Parse(line[values[3]]) : 0;
            return new FeNode(id, x, y, z);
        }
        private static void ReadRows<T>(InpLineReader rows, RowReader<T> parse, Action<T> add)
        {
            const int batchSize = 8192;
            int workers = Math.Min(4, Environment.ProcessorCount);
            if (workers > 1 && rows.Remaining >= 2 * batchSize)
            {
                // Keep one bounded batch alive while workers parse independent records. Only the caller updates the model.
                char[] buffer = ArrayPool<char>.Shared.Rent(512 * 1024);
                ReadOnlyMemory<char>[] lines = ArrayPool<ReadOnlyMemory<char>>.Shared.Rent(batchSize);
                T[] results = ArrayPool<T>.Shared.Rent(batchSize);
                try
                {
                    while (rows.Remaining >= batchSize)
                    {
                        int count = 0;
                        int offset = 0;
                        while (count < batchSize)
                        {
                            ReadOnlySpan<char> line = rows.ReadRow();
                            if (line.Length > buffer.Length - offset)
                            {
                                lines[count++] = line.ToString().AsMemory();
                                break;
                            }
                            line.CopyTo(buffer.AsSpan(offset));
                            lines[count++] = buffer.AsMemory(offset, line.Length);
                            offset += line.Length;
                        }
                        try
                        {
                            Parallel.For(0, workers, worker =>
                            {
                                int end = count * (worker + 1) / workers;
                                for (int i = count * worker / workers; i < end; i++)
                                {
                                    ReadOnlySpan<char> line = lines[i].Span;
                                    if (!line.StartsWith('*')) results[i] = parse(line, null);
                                }
                            });
                        }
                        catch (AggregateException)
                        {
                            // Replay in file order for continuation lines and to report the original first error.
                            InpLineReader replay = new InpLineReader(lines, count, rows);
                            ReadSequentialRows(replay, parse, add);
                            break;
                        }
                        for (int i = 0; i < count; i++)
                        {
                            if (!lines[i].Span.StartsWith('*')) add(results[i]);
                        }
                    }
                }
                finally
                {
                    ArrayPool<T>.Shared.Return(results, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
                    ArrayPool<ReadOnlyMemory<char>>.Shared.Return(lines, true);
                    ArrayPool<char>.Shared.Return(buffer);
                }
            }
            ReadSequentialRows(rows, parse, add);
        }
        private static void ReadSequentialRows<T>(InpLineReader rows, RowReader<T> parse, Action<T> add)
        {
            while (rows.Remaining > 0)
            {
                ReadOnlySpan<char> line = rows.ReadRow();
                if (!line.StartsWith('*')) add(parse(line, rows));
            }
        }
        private static void AddNodes(string header, InpLineReader rows, Dictionary<int, FeNode> nodes,
                                     Dictionary<string, FeNodeSet> nodeSets)
        {
            //*NODE, NSET = Nall
            string nodeSetName = null;
            string[] record1;
            string[] record2;
            // Line 0 - keyword
            record1 = header.Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
            foreach (var rec in record1)
            {
                record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                if (record2.Length == 2)
                {
                    if (record2[0].Trim().ToUpper() == "NSET") nodeSetName = record2[1].Trim();
                }
            }
            if (nodes.Count == 0) nodes.EnsureCapacity(rows.Remaining);
            HashSet<int> ids = nodeSetName == null ? null : new HashSet<int>(rows.Remaining);
            ReadRows<FeNode>(rows, ReadNode, node =>
            {
                ids?.Add(node.Id);
                nodes.Add(node.Id, node);
            });
            //
            if (ids != null && ids.Count > 0)
            {
                FeNodeSet nodeSet;
                if (nodeSets.TryGetValue(nodeSetName, out nodeSet))
                {
                    ids.UnionWith(nodeSet.Labels);
                    nodeSet.Labels = ids.ToArray();
                }
                else
                {
                    nodeSet = new FeNodeSet(nodeSetName, ids.ToArray());
                    nodeSets.Add(nodeSetName, nodeSet);
                }
            }

        }
        private static void AddElements(string header, InpLineReader rows, Dictionary<int, FeElement> elements,
                                        List<InpElementSet> inpElementTypeSets)
        {
            try
            {
                string elementType = null;
                string elementSetName = null;
                string[] record1;
                string[] record2;
                // *Element, type=C3D4, ELSET=PART1
                record1 = header.Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                //
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length == 2)
                    {
                        if (record2[0].Trim().ToUpper() == "TYPE") elementType = record2[1].Trim().ToUpper();
                        else if (record2[0].Trim().ToUpper() == "ELSET") elementSetName = record2[1].Trim();
                    }
                }
                if (elementType == null) return;
                // Use an exact match whenever possible. For unsupported formulations, use the longest supported
                // prefix so, for example, C3D20RH resolves to C3D20R rather than C3D20.
                string originalElementType = elementType;
                RowReader<FeElement> elementReader;
                if (!TryGetElementReader(elementType, out elementType, out elementReader))
                    throw new Exception("The element type '" + originalElementType + "' is not supported.");
                // Notify once per *ELEMENT block while allowing the compatible element topology to be imported.
                if (elementType != originalElementType)
                {
                    AddWarning("The element type '" + originalElementType + "' is not directly supported and was imported as '" +
                               elementType + "'. Formulation-specific behavior may be lost.");
                }
                //
                if (elements.Count == 0) elements.EnsureCapacity(rows.Remaining);
                List<int> elementIds = new List<int>(rows.Remaining);
                ReadRows(rows, elementReader, element =>
                {
                    elementIds.Add(element.Id);
                    elements.Add(element.Id, element);
                });
                // Find element set
                InpElementSet inpSet = null;
                foreach (var entry in inpElementTypeSets)
                {
                    if (entry.Name == elementSetName)   // both names can be null - must be like this for sets without names
                    {
                        inpSet = entry;
                        break;
                    }
                }
                // Create new set
                if (inpSet == null)
                {
                    inpSet = new InpElementSet(elementSetName, new HashSet<string>(), new HashSet<int>(elementIds.Count));
                    inpElementTypeSets.Add(inpSet);
                }
                // Add type and labels
                inpSet.InpElementTypeNames.Add(elementType);
                inpSet.ElementLabels.UnionWith(elementIds);
            }
            catch (Exception ex)
            {
                AddError(ex.Message);
            }
        }
        private static bool IsElementTypeSupported(string header)
        {
            string elementType = new InpKeywordLine(header).GetUpper("TYPE");
            // The writer has no trusses
            return elementType == null || !elementType.StartsWith("T3D") && TryGetElementReader(elementType, out _, out _);
        }
        private static bool TryGetElementReader(string elementType, out string supportedElementType,
                                                out RowReader<FeElement> elementReader)
        {
            supportedElementType = elementType;
            if (_elementReaders.TryGetValue(elementType, out elementReader)) return true;
            // Find the most specific supported prefix. Dictionary enumeration order is not relied upon.
            supportedElementType = null;
            elementReader = null;
            foreach (var entry in _elementReaders)
            {
                if (elementType.StartsWith(entry.Key, StringComparison.Ordinal) &&
                    (supportedElementType == null || entry.Key.Length > supportedElementType.Length))
                {
                    supportedElementType = entry.Key;
                    elementReader = entry.Value;
                }
            }
            return supportedElementType != null;
        }
        // Part name
        private static string GetPartName(string[] lines)
        {
            if (lines.Length > 0)
            {
                string[] tmp = lines[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                foreach (var keyword in tmp)
                {
                    if (keyword.Trim().ToUpper().StartsWith("NAME="))
                    {
                        tmp = tmp[1].Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                        if (tmp.Length == 2) return tmp[1].Trim();
                    }
                }
            }
            return null;
        }
        // Node/Element set
        private static void GetNodeOrElementSet(string keywordName, string[] lines, FeMesh mesh, out string name, out int[] ids,
                                                InpKeptElements keptElements = null)
        {
            name = null;
            ids = null;
            //
            try
            {
                bool generate = false;
                string[] record1;
                string[] record2;
                // *NSET,NSET=SET1,GENERATE
                record1 = lines[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                //
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length == 1)
                    {
                        if (record2[0].Trim().ToUpper() == "GENERATE") generate = true;
                    }
                    else if (record2.Length == 2)
                    {
                        if (record2[0].Trim().ToUpper() == keywordName.ToUpper()) name = record2[1].Trim();
                    }
                }
                if (name == null) WriteDataToOutputStatic("There is a set name missing in the line: " + lines[0]);
                //
                List<int> setIds = new List<int>();
                if (generate)   // can be written in more than one line
                {
                    // Line 0 is the line with the keyword
                    for (int i = 1; i < lines.Length; i++)
                    {
                        record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                        //
                        if (record1.Length <= 3)
                        {
                            int start = int.Parse(record1[0]);
                            int end = int.Parse(record1[1]);
                            int step = 1;
                            if (record1.Length == 3) step = int.Parse(record1[2]);

                            for (int j = start; j <= end; j += step) setIds.Add(j);
                        }
                        else throw new CaeGlobals.CaeException("When node set is defined using GENERATE parameter at most three node ids are expected.");
                    }
                    ids = setIds.ToArray();
                }
                else
                {
                    int intId;
                    string setName;
                    FeNodeSet nodeSet;
                    FeElementSet elementSet;
                    BasePart part;
                    //
                    for (int i = 1; i < lines.Length; i++)
                    {
                        ReadOnlySpan<char> line = lines[i];
                        foreach (Range field in line.SplitAny(FieldSeparators))
                        {
                            ReadOnlySpan<char> id = line[field];
                            if (id.IsEmpty) continue;
                            if (int.TryParse(id, out intId)) setIds.Add(intId);
                            else
                            {
                                setName = id.ToString();
                                HashSet<int> keptIds = null;
                                if (keptElements != null && keptElements.TryGetSet(setName, out keptIds)) setIds.AddRange(keptIds);
                                //
                                if (keywordName == "NSET" && mesh.NodeSets.TryGetValue(setName, out nodeSet))
                                {
                                    setIds.AddRange(nodeSet.Labels);
                                }
                                else if (keywordName == "ELSET" && mesh.ElementSets.TryGetValue(setName, out elementSet))
                                {
                                    setIds.AddRange(elementSet.Labels);
                                }
                                else if (keywordName == "ELSET" && mesh.Parts.TryGetValue(setName, out part))
                                {
                                    setIds.AddRange(part.Labels);
                                }
                                else if (keptIds == null)
                                    WriteDataToOutputStatic("The set named '" + setName + "' was not found.");
                            }
                        }
                    }
                    ids = setIds.ToArray();
                    Array.Sort(ids);
                }
            }
            catch (Exception ex)
            {
                WriteDataToOutputStatic(ex.Message);
            }
        }
        // The solver accepts a set with the ids of nodes or elements that do not exist, a set of the model is then invalid
        private static int[] GetExistingIds<T>(string[] dataSet, int[] ids, Dictionary<int, T> items)
        {
            if (ids == null || ids.All(items.ContainsKey)) return ids;
            //
            int[] existingIds = ids.Where(items.ContainsKey).ToArray();
            if (existingIds.Length == 0) return ids;
            AddWarning((ids.Length - existingIds.Length) + " ids that do not exist were left out of the set: " + dataSet[0]);
            return existingIds;
        }
        // Surface
        private static FeSurface GetSurface(string[] lines, FeMesh mesh, bool twoD)
        {
            // *Surface, name=Surface-2, type=Element
            // internal-2_Surface-2_S2, S2
            // internal-3_Surface-2_S6, S6
            // 15, S5
            // 81, S5
            //
            // *Surface, type = NODE, name = _T0_Part - 1 - 1_SN, internal
            // _T0_Part-1-1_SN
            string name = null;
            FeSurfaceType type = FeSurfaceType.Element;
            string[] record1;
            string[] record2;
            //
            try
            {
                record1 = lines[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                //
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length == 2)
                    {
                        if (record2[0].Trim().ToUpper() == "NAME") name = record2[1].Trim();
                        else if (record2[0].Trim().ToUpper() == "TYPE")
                        {
                            if (record2[1].Trim().ToUpper() == "ELEMENT") type = FeSurfaceType.Element;
                            else if (record2[1].Trim().ToUpper() == "NODE") type = FeSurfaceType.Node;
                            else
                            {
                                _errors.Add("Surface type is not defined: " + lines[0]);
                                return null;
                            }
                        }
                    }
                }
                if (name == null)
                {
                    _errors.Add("Surface name is not defined: " + lines[0]);
                    return null;
                }
                //
                FeSurface surface = new FeSurface(name);
                surface.Type = type;
                //
                if (type == FeSurfaceType.Element)
                {
                    surface.CreatedFrom = FeSurfaceCreatedFrom.Faces;
                    // Line 0 is the line with the keyword
                    int elementId;
                    FeFaceName faceName;
                    List<string> faceRegions;
                    Dictionary<FeFaceName, List<string>> faceNameRegions = new Dictionary<FeFaceName, List<string>>();
                    for (int i = 1; i < lines.Length; i++)
                    {
                        record1 = lines[i].Split(_splitter, StringSplitOptions.RemoveEmptyEntries);
                        //
                        if (record1.Length == 2)
                        {
                            faceName = FeFaceName.Empty;
                            if (twoD) faceName = GetFaceName2D(record1[1].ToUpper());
                            else Enum.TryParse<FeFaceName>(record1[1].ToUpper(), out faceName);
                            if (faceName == FeFaceName.Empty)
                            {
                                _errors.Add("The face type '" + record1[1] + "' of the surface '" + name +
                                            "' is not supported: " + lines[0]);
                                return null;
                            }
                            //
                            if (!faceNameRegions.TryGetValue(faceName, out faceRegions))
                            {
                                faceRegions = new List<string>();
                                faceNameRegions.Add(faceName, faceRegions);
                            }
                            faceRegions.Add(record1[0]);
                        }
                        else
                        {
                            _errors.Add("When surface face is defined an element set name and face type are expected: " + lines[0]);
                            return null;
                        }
                    }
                    // A surface keeps one element set for each face type: an element set that has its face type to itself
                    // is kept, while elements given by their ids and element sets sharing a face type are collected
                    foreach (var entry in faceNameRegions)
                    {
                        if (entry.Value.Count == 1 && !int.TryParse(entry.Value[0], out elementId) &&
                            (mesh.ElementSets.ContainsKey(entry.Value[0]) || !mesh.Parts.ContainsKey(entry.Value[0])))
                        {
                            if (!mesh.ElementSets.ContainsKey(entry.Value[0]))
                                _errors.Add("The element set '" + entry.Value[0] + "' of the surface '" + name +
                                            "' was not found.");
                            surface.AddElementFace(entry.Key, entry.Value[0]);
                        }
                        else surface.AddElementFace(entry.Key, AddSurfaceElementSet(name, entry.Key, entry.Value, mesh));
                    }
                }
                else if (type == FeSurfaceType.Node)
                {
                    surface.CreatedFrom = FeSurfaceCreatedFrom.NodeSet;
                    //
                    if (lines.Length != 2)
                    {
                        _errors.Add("When surface with type NODE is defined one node set name is expected: " + lines[0]);
                        return null;
                    }
                    // Line 0 is the line with the keyword    
                    record1 = lines[1].Split(_splitter, StringSplitOptions.RemoveEmptyEntries);
                    if (record1.Length == 1)
                    {
                        surface.CreatedFromNodeSetName = record1[0];
                    }
                    else
                    {
                        _errors.Add("When surface with type NODE is defined one node set name is expected: " + lines[0]);
                        return null;
                    }
                }
                //
                return surface;
            }
            catch
            {
                if (name != null) name = " '" + name + "'";
                else name = "";
                _errors.Add("Failed to import surface" + name + ": " + lines[0]);
                return null;
            }
        }
        private static FeFaceName GetFaceName2D(string name)
        {
            // The edges of the elements of a 2D model are the faces S3 to S6 of a shell element
            if (name == "N") return FeFaceName.S1;
            else if (name == "P") return FeFaceName.S2;
            else if (name == "S1") return FeFaceName.S3;
            else if (name == "S2") return FeFaceName.S4;
            else if (name == "S3") return FeFaceName.S5;
            else if (name == "S4") return FeFaceName.S6;
            else return FeFaceName.Empty;
        }
        private static string AddSurfaceElementSet(string surfaceName, FeFaceName faceName, List<string> regions, FeMesh mesh)
        {
            int elementId;
            bool allFound = true;
            BasePart part;
            FeElementSet elementSet;
            HashSet<int> elementIds = new HashSet<int>();
            //
            foreach (string region in regions)
            {
                if (int.TryParse(region, out elementId))
                {
                    if (mesh.Elements.ContainsKey(elementId)) elementIds.Add(elementId);
                    else
                    {
                        allFound = false;
                        _errors.Add("The element " + elementId + " of the surface '" + surfaceName + "' was not found.");
                    }
                }
                else if (mesh.ElementSets.TryGetValue(region, out elementSet)) elementIds.UnionWith(elementSet.Labels);
                else if (mesh.Parts.TryGetValue(region, out part)) elementIds.UnionWith(part.Labels);
                else
                {
                    allFound = false;
                    _errors.Add("The element set '" + region + "' of the surface '" + surfaceName + "' was not found.");
                }
            }
            //
            string elementSetName = FeMesh.GetNextFreeInternalName(mesh.ElementSets, surfaceName + "_" + faceName);
            if (elementIds.Count > 0)
            {
                mesh.AddElementSet(new FeElementSet(elementSetName, elementIds.ToArray()));
                // A surface that lost a part of its faces must not pass for a complete one
                if (!allFound) mesh.ElementSets[elementSetName].Valid = false;
            }
            return elementSetName;
        }
        // Material
        private static Material GetMaterial(string[][] dataSets, ref int dataSetId, List<CalculixUserKeyword> userKeywords)
        {
            // *Material, Name=S235
            Material material = null;
            string name = null;
            string[] record1;
            string[] record2;
            string[] dataSet = null;
            //
            try
            {
                dataSet = dataSets[dataSetId];
                record1 = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                //
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length == 2)
                    {
                        if (record2[0].Trim().ToUpper() == "NAME")
                        {
                            name = record2[1].Trim();
                            break;
                        }
                    }
                }
                dataSetId++;
                //
                if (name != null)
                {
                    string keyword;
                    bool temperatureDependent;
                    material = new Material(name);
                    //
                    for (int i = dataSetId; i < dataSets.Length; i++)
                    {
                        dataSetId = i;
                        dataSet = dataSets[dataSetId];
                        keyword = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToUpper();
                        //
                        if (keyword == "*DENSITY")
                        {
                            Density density = GetMaterialDensity(dataSet, out temperatureDependent);
                            if (density != null) material.AddProperty(density);
                            if (temperatureDependent) material.TemperatureDependent = true;
                        }
                        else if (keyword == "*SLIP WEAR")
                        {
                            SlipWear slipWear = GetMaterialSlipWear(dataSet, out temperatureDependent);
                            if (slipWear != null) material.AddProperty(slipWear);
                            if (temperatureDependent) material.TemperatureDependent = true;
                        }
                        else if (keyword == "*ELASTIC")
                        {
                            string elasticityType = GetMaterialElasticityType(dataSet[0]);
                            if (elasticityType == null || elasticityType.StartsWith("ISO"))
                            {
                                Elastic elastic = GetMaterialElasticity(dataSet, out temperatureDependent);
                                if (elastic != null) material.AddProperty(elastic);
                                if (temperatureDependent) material.TemperatureDependent = true;
                            }
                            else if (elasticityType == "ENGINEERINGCONSTANTS")
                            {
                                ElasticEngineeringConstants elastic =
                                    GetMaterialElasticEngineeringConstants(dataSet, out temperatureDependent);
                                if (elastic != null) material.AddProperty(elastic);
                                if (temperatureDependent) material.TemperatureDependent = true;
                            }
                            else if (elasticityType == "LAMINA")
                            {
                                ElasticLamina elastic = GetMaterialElasticLamina(dataSet, out temperatureDependent);
                                if (elastic != null) material.AddProperty(elastic);
                                if (temperatureDependent) material.TemperatureDependent = true;
                            }
                            else
                            {
                                CalculixUserKeyword userKeyword = new CalculixUserKeyword(dataSet.ToRows(dataSet.Length));
                                userKeyword.Parent = material;
                                userKeywords.Add(userKeyword);
                            }
                        }
                        else if (keyword == "*PLASTIC")
                        {
                            Plastic plastic = GetMaterialPlasticity(dataSet, out temperatureDependent);
                            if (plastic != null) material.AddProperty(plastic);
                            if (temperatureDependent) material.TemperatureDependent = true;
                        }
                        else if (keyword == "*HYPERELASTIC")
                        {
                            HyperelasticModel model;
                            int order;
                            if (TryGetMaterialHyperelasticModel(dataSet[0], out model, out order))
                            {
                                Hyperelastic hyperelastic = GetMaterialHyperelasticity(dataSet, model, order,
                                                                                       out temperatureDependent);
                                if (hyperelastic != null) material.AddProperty(hyperelastic);
                                if (temperatureDependent) material.TemperatureDependent = true;
                            }
                            else
                            {
                                CalculixUserKeyword userKeyword = new CalculixUserKeyword(dataSet.ToRows(dataSet.Length));
                                userKeyword.Parent = material;
                                userKeywords.Add(userKeyword);
                            }
                        }
                        // Thermal
                        else if (keyword == "*EXPANSION" && IsIsotropic(dataSet[0]))
                        {
                            ThermalExpansion thermalExpansion = GetMaterialThermalExpansion(dataSet, out temperatureDependent);
                            if (thermalExpansion != null) material.AddProperty(thermalExpansion);
                            if (temperatureDependent) material.TemperatureDependent = true;
                        }
                        else if (keyword == "*CONDUCTIVITY" && IsIsotropic(dataSet[0]))
                        {
                            ThermalConductivity thermalConductivity =
                                GetMaterialThermalConductivity(dataSet, out temperatureDependent);
                            if (thermalConductivity != null) material.AddProperty(thermalConductivity);
                            if (temperatureDependent) material.TemperatureDependent = true;
                        }
                        else if (keyword == "*SPECIFIC HEAT")
                        {
                            SpecificHeat specificHeat = GetMaterialSpecificHeat(dataSet, out temperatureDependent);
                            if (specificHeat != null) material.AddProperty(specificHeat);
                            if (temperatureDependent) material.TemperatureDependent = true;
                        }
                        else if (_materialKeywords.Contains(keyword))
                        {
                            // User keyword
                            CalculixUserKeyword userKeyword = new CalculixUserKeyword(dataSet.ToRows(dataSet.Length));
                            userKeyword.Parent = material;
                            userKeywords.Add(userKeyword);
                        }
                        else
                        {
                            dataSetId--;
                            break;
                        }
                    }
                }
                else _errors.Add("Material name not found: " + dataSet[0]);
                //
                return material;
            }
            catch
            {
                if (name != null) name = " '" + name + "'";
                else name = "";
                _errors.Add("Failed to import material" + name + ": " + (dataSet != null ? dataSet.ToRows() : ""));
                return null;
            }
        }
        private static Density GetMaterialDensity(string[] lines, out bool temperatureDependent)
        {
            // *Density     
            // 7.85E-09, 0  
            // 7.80E-09, 100
            string[] record1;
            temperatureDependent = false;
            try
            {
                double rho;
                double T;
                double[][] densityTemp = new double[lines.Length - 1][];
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    rho = double.Parse(record1[0]);
                    T = 0;
                    if (record1.Length == 2)
                    {
                        T = double.Parse(record1[1]);
                        temperatureDependent = true;
                    }
                    densityTemp[i - 1] = new double[] { rho, T };
                }
                //
                Density density = new Density(densityTemp);
                return density;
            }
            catch
            {
                _errors.Add("Failed to import density: " + lines.ToRows());
                return null;
            }
        }
        private static SlipWear GetMaterialSlipWear(string[] lines, out bool temperatureDependent)
        {
            // *Slip wear     
            // 60, 0.01
            string[] record1;
            temperatureDependent = false;
            try
            {
                double hardness = 0;
                double wearCoefficient = 0;
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    hardness = double.Parse(record1[0]);
                    wearCoefficient = double.Parse(record1[1]);
                }
                //
                SlipWear slipWear = new SlipWear(hardness, wearCoefficient);
                return slipWear;
            }
            catch
            {
                _errors.Add("Failed to import slip wear: " + lines.ToRows());
                return null;
            }
        }
        private static bool IsIsotropic(string keywordLine)
        {
            string type = GetMaterialElasticityType(keywordLine);
            return type == null || !(type.StartsWith("ORTHO") || type.StartsWith("ANISO"));
        }
        private static string GetMaterialElasticityType(string keywordLine)
        {
            string[] records = keywordLine.Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < records.Length; i++)
            {
                string[] parameter = records[i].Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                if (parameter.Length == 2 && parameter[0].Trim().ToUpper() == "TYPE")
                    return parameter[1].Trim().Replace(" ", "").ToUpper();
            }
            return null;
        }
        private static Elastic GetMaterialElasticity(string[] lines, out bool temperatureDependent)
        {
            // *Elastic        
            // 210000, 0.3, 0  
            // 180000, 0.3, 100
            string[] record1;
            temperatureDependent = false;
            try
            {
                double E;
                double v;
                double T;
                double[][] youngsPoissonsTemp = new double[lines.Length - 1][];
                //
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    //
                    E = double.Parse(record1[0]);
                    v = double.Parse(record1[1]);
                    T = 0;
                    if (record1.Length == 3)
                    {
                        T = double.Parse(record1[2]);
                        temperatureDependent = true;
                    }
                    //
                    youngsPoissonsTemp[i - 1] = new double[] { E, v, T };
                }
                //
                Elastic elastic = new Elastic(youngsPoissonsTemp);
                return elastic;
            }
            catch
            {
                _errors.Add("Failed to import elasticity: " + lines.ToRows());
                return null;
            }
        }
        private static ElasticEngineeringConstants GetMaterialElasticEngineeringConstants(string[] lines,
                                                                                           out bool temperatureDependent)
        {
            // *Elastic, Type=Engineering constants
            // E1, E2, E3, v12, v13, v23, G12, G13
            // G23, T
            temperatureDependent = false;
            try
            {
                int dataLineCount = lines.Length - 1;
                if (dataLineCount == 0 || dataLineCount % 2 != 0)
                    throw new FormatException("Engineering constants must be defined by pairs of data lines.");
                //
                int dataPointCount = dataLineCount / 2;
                bool? hasTemperature = null;
                double[][] engineeringConstantsTemp = new double[dataPointCount][];
                for (int i = 0; i < dataPointCount; i++)
                {
                    string[] record1 = lines[1 + 2 * i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    string[] record2 = lines[2 + 2 * i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    if (record1.Length != 8 || record2.Length < 1 || record2.Length > 2)
                        throw new FormatException("An engineering constants data point must contain 9 constants and an " +
                                                  "optional temperature.");
                    //
                    engineeringConstantsTemp[i] = new double[ElasticEngineeringConstants.NumberOfValues];
                    for (int j = 0; j < 8; j++) engineeringConstantsTemp[i][j] = double.Parse(record1[j]);
                    engineeringConstantsTemp[i][ElasticEngineeringConstants.ShearModulus23Id] = double.Parse(record2[0]);
                    bool rowHasTemperature = record2.Length == 2;
                    if (hasTemperature.HasValue && hasTemperature.Value != rowHasTemperature)
                        throw new FormatException("All engineering constants data points must use the same temperature format.");
                    //
                    hasTemperature = rowHasTemperature;
                    if (rowHasTemperature)
                    {
                        engineeringConstantsTemp[i][ElasticEngineeringConstants.TemperatureId] = double.Parse(record2[1]);
                        temperatureDependent = true;
                    }
                }
                //
                ElasticEngineeringConstants elastic = new ElasticEngineeringConstants(engineeringConstantsTemp);
                if (temperatureDependent) elastic.CheckTemperatures();
                return elastic;
            }
            catch
            {
                _errors.Add("Failed to import elasticity using engineering constants: " + lines.ToRows());
                return null;
            }
        }
        private static ElasticLamina GetMaterialElasticLamina(string[] lines, out bool temperatureDependent)
        {
            // *Elastic, Type=Lamina
            // E1, E2, v12, G12, G13, G23, T
            temperatureDependent = false;
            try
            {
                int dataPointCount = lines.Length - 1;
                if (dataPointCount == 0) throw new FormatException("At least one lamina data point must be defined.");
                //
                bool? hasTemperature = null;
                double[][] laminaConstantsTemp = new double[dataPointCount][];
                for (int i = 0; i < dataPointCount; i++)
                {
                    string[] record = lines[i + 1].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    if (record.Length < 6 || record.Length > 7)
                        throw new FormatException("A lamina data point must contain 6 constants and an optional temperature.");
                    //
                    laminaConstantsTemp[i] = new double[ElasticLamina.NumberOfValues];
                    for (int j = 0; j < 6; j++) laminaConstantsTemp[i][j] = double.Parse(record[j]);
                    bool rowHasTemperature = record.Length == 7;
                    if (hasTemperature.HasValue && hasTemperature.Value != rowHasTemperature)
                        throw new FormatException("All lamina data points must use the same temperature format.");
                    //
                    hasTemperature = rowHasTemperature;
                    if (rowHasTemperature)
                    {
                        laminaConstantsTemp[i][ElasticLamina.TemperatureId] = double.Parse(record[6]);
                        temperatureDependent = true;
                    }
                }
                //
                ElasticLamina elastic = new ElasticLamina(laminaConstantsTemp);
                if (temperatureDependent) elastic.CheckTemperatures();
                return elastic;
            }
            catch
            {
                _errors.Add("Failed to import lamina elasticity: " + lines.ToRows());
                return null;
            }
        }
        private static bool TryGetMaterialHyperelasticModel(string keywordLine, out HyperelasticModel model,
                                                            out int order)
        {
            // *Hyperelastic, Ogden, N=2
            model = HyperelasticModel.Polynomial;
            order = 1;
            string[] records = keywordLine.Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < records.Length; i++)
            {
                string[] parameter = records[i].Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                string name = parameter[0].Trim().Replace(" ", "").Replace("-", "").ToUpper();
                if (parameter.Length == 2 && name == "N")
                {
                    if (!int.TryParse(parameter[1].Trim(), out order) || order < 1 || order > Hyperelastic.MaxOrder)
                        return false;
                }
                else if (parameter.Length == 1 && name == "ARRUDABOYCE") model = HyperelasticModel.ArrudaBoyce;
                else if (parameter.Length == 1 && name == "MOONEYRIVLIN") model = HyperelasticModel.MooneyRivlin;
                else if (parameter.Length == 1 && name == "NEOHOOKE") model = HyperelasticModel.NeoHooke;
                else if (parameter.Length == 1 && name == "OGDEN") model = HyperelasticModel.Ogden;
                else if (parameter.Length == 1 && name == "POLYNOMIAL") model = HyperelasticModel.Polynomial;
                else if (parameter.Length == 1 && name == "REDUCEDPOLYNOMIAL")
                    model = HyperelasticModel.ReducedPolynomial;
                else if (parameter.Length == 1 && name == "YEOH") model = HyperelasticModel.Yeoh;
                else return false;
            }
            if (!Hyperelastic.HasOrder(model)) order = 1;
            return true;
        }
        private static Hyperelastic GetMaterialHyperelasticity(string[] lines, HyperelasticModel model, int order,
                                                               out bool temperatureDependent)
        {
            // *Hyperelastic, Polynomial, N=3
            // C10, C01, C20, C11, C02, C30, C21, C12
            // C03, D1, D2, D3, T
            temperatureDependent = false;
            try
            {
                int coefficientCount = Hyperelastic.GetCoefficientNames(model, order).Length;
                int linesPerDataPoint = coefficientCount > 8 ? 2 : 1;
                int dataLineCount = lines.Length - 1;
                if (dataLineCount == 0 || dataLineCount % linesPerDataPoint != 0)
                    throw new FormatException("Hyperelastic data points must be defined by " + linesPerDataPoint +
                                              " data lines.");
                //
                int dataPointCount = dataLineCount / linesPerDataPoint;
                bool? hasTemperature = null;
                double[][] coefficientsTemp = new double[dataPointCount][];
                for (int i = 0; i < dataPointCount; i++)
                {
                    List<string> records = new List<string>();
                    for (int j = 0; j < linesPerDataPoint; j++)
                        records.AddRange(lines[1 + i * linesPerDataPoint + j].Split(_splitterComma,
                                                                                    StringSplitOptions.RemoveEmptyEntries));
                    if (records.Count != coefficientCount && records.Count != coefficientCount + 1)
                        throw new FormatException("A hyperelastic data point must contain " + coefficientCount +
                                                  " constants and an optional temperature.");
                    //
                    bool rowHasTemperature = records.Count == coefficientCount + 1;
                    if (hasTemperature.HasValue && hasTemperature.Value != rowHasTemperature)
                        throw new FormatException("All hyperelastic data points must use the same temperature format.");
                    hasTemperature = rowHasTemperature;
                    //
                    coefficientsTemp[i] = new double[coefficientCount + 1];
                    for (int j = 0; j < records.Count; j++) coefficientsTemp[i][j] = double.Parse(records[j]);
                    if (rowHasTemperature) temperatureDependent = true;
                }
                //
                Hyperelastic hyperelastic = new Hyperelastic(model, order, coefficientsTemp);
                if (temperatureDependent) hyperelastic.CheckTemperatures();
                return hyperelastic;
            }
            catch
            {
                _errors.Add("Failed to import hyperelasticity: " + lines.ToRows());
                return null;
            }
        }
        private static Plastic GetMaterialPlasticity(string[] lines, out bool temperatureDependent)
        {
            // *Plastic, Hardening=Kinematic
            // 235, 0,   0  
            // 400, 0.2, 0  
            // 200, 0,   100
            // 350, 0.2, 100
            string[] record1;
            temperatureDependent = false;
            try
            {
                PlasticHardening hardening = PlasticHardening.Isotropic;
                double stress;
                double strain;
                double T;
                double[][] stressStrainTemp = new double[lines.Length - 1][];
                //
                record1 = lines[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                if (record1.Length > 1)
                {
                    record1 = record1[1].Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    hardening = (PlasticHardening)Enum.Parse(typeof(PlasticHardening), record1[1].Replace(" ", ""), true);
                }
                //
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    stress = double.Parse(record1[0]);
                    strain = double.Parse(record1[1]);
                    T = 0;
                    if (record1.Length == 3)
                    {
                        T = double.Parse(record1[2]);
                        temperatureDependent = true;
                    }
                    stressStrainTemp[i - 1] = new double[] { stress, strain, T };
                }
                //
                Plastic plastic = new Plastic(stressStrainTemp);
                plastic.Hardening = hardening;
                return plastic;
            }
            catch
            {
                _errors.Add("Failed to import plasticity: " + lines.ToRows());
                return null;
            }
        }
        // Thermal
        private static ThermalExpansion GetMaterialThermalExpansion(string[] lines, out bool temperatureDependent)
        {
            // *Expansion, Zero=20
            // 4.E-6,-1300
            // 12.E-6,-100
            // 20.E-6,1100
            // 28.E-6,2300
            string[] record1;
            string[] record2;
            temperatureDependent = false;
            try
            {
                double exp;
                double T;
                // Calculix takes the reference temperature as 0 when the keyword line does not give it
                double zeroTemperature = 0;
                double[][] thermalExpansionTemp = new double[lines.Length - 1][];
                //
                record1 = lines[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length == 2 && record2[0].Trim().ToUpper() == "ZERO")
                        zeroTemperature = InpKeywordLine.ParseDouble(record2[1]);
                }
                //
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    exp = double.Parse(record1[0]);
                    T = 0;
                    if (record1.Length == 2)
                    {
                        T = double.Parse(record1[1]);
                        temperatureDependent = true;
                    }
                    thermalExpansionTemp[i - 1] = new double[] { exp, T };
                }
                //
                if (thermalExpansionTemp.All(row => row[0] == 0))
                {
                    AddWarning("The thermal expansion of 0 has no effect and was not imported.");
                    return null;
                }
                ThermalExpansion thermalExpansion = new ThermalExpansion(thermalExpansionTemp);
                thermalExpansion.ZeroTemperature = new EquationContainer(typeof(StringTemperatureConverter), zeroTemperature);
                return thermalExpansion;
            }
            catch
            {
                _errors.Add("Failed to import thermal expansion: " + lines.ToRows());
                return null;
            }
        }
        private static ThermalConductivity GetMaterialThermalConductivity(string[] lines, out bool temperatureDependent)
        {
            // *Conductivity
            // 14, 0
            // 20, 100
            string[] record1;
            temperatureDependent = false;
            try
            {
                double con;
                double T;
                double[][] thermalConductivityTemp = new double[lines.Length - 1][];
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    con = double.Parse(record1[0]);
                    T = 0;
                    if (record1.Length == 2)
                    {
                        T = double.Parse(record1[1]);
                        temperatureDependent = true;
                    }
                    thermalConductivityTemp[i - 1] = new double[] { con, T };
                }
                //
                ThermalConductivity thermalConductivity = new ThermalConductivity(thermalConductivityTemp);
                return thermalConductivity;
            }
            catch
            {
                _errors.Add("Failed to import thermal conductivity: " + lines.ToRows());
                return null;
            }
        }
        private static SpecificHeat GetMaterialSpecificHeat(string[] lines, out bool temperatureDependent)
        {
            // *Specific heat
            // 440000000, 0
            // 460000000, 100
            string[] record1;
            temperatureDependent = false;
            try
            {
                double sh;
                double T;
                double[][] specificHeatTemp = new double[lines.Length - 1][];
                for (int i = 1; i < lines.Length; i++)
                {
                    record1 = lines[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    sh = double.Parse(record1[0]);
                    T = 0;
                    if (record1.Length == 2)
                    {
                        T = double.Parse(record1[1]);
                        temperatureDependent = true;
                    }
                    specificHeatTemp[i - 1] = new double[] { sh, T };
                }
                //
                SpecificHeat specificHeat = new SpecificHeat(specificHeatTemp);
                return specificHeat;
            }
            catch
            {
                _errors.Add("Failed to import specific heat: " + lines.ToRows());
                return null;
            }
        }
        // Surface interaction
        private static SurfaceInteraction GetSurfaceInteraction(string[][] dataSets, ref int dataSetId,
                                                                List<CalculixUserKeyword> userKeywords)
        {
            // *Surface interaction, Name=Surface_interaction-1
            SurfaceInteraction surfaceInteraction = null;
            string name = null;
            string[] record1;
            string[] record2;
            string[] dataSet = null;
            //
            try
            {
                dataSet = dataSets[dataSetId];
                record1 = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                //
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length == 2)
                    {
                        if (record2[0].Trim().ToUpper() == "NAME")
                        {
                            name = record2[1].Trim();
                            break;
                        }
                    }
                }                
                dataSetId++;
                //
                if (name != null)
                {
                    string keyword;
                    surfaceInteraction = new SurfaceInteraction(name);
                    //
                    for (int i = dataSetId; i < dataSets.Length; i++)
                    {
                        dataSetId = i;
                        dataSet = dataSets[i];
                        keyword = InpKeywordLine.Normalize(dataSet[0].Split(',')[0]);
                        //
                        if (_surfaceInteractionKeywords.Contains(keyword))
                        {
                            if (InpInteractionReader.TryReadProperty(surfaceInteraction, dataSet)) continue;
                            // User keyword
                            CalculixUserKeyword userKeyword = new CalculixUserKeyword(dataSet.ToRows(dataSet.Length));
                            userKeyword.Parent = surfaceInteraction;
                            userKeywords.Add(userKeyword);
                        }
                        else
                        {
                            dataSetId--;
                            break;
                        }                        
                    }
                }
                else _errors.Add("Surface interaction name not found: " + dataSet.ToRows());
                //
                return surfaceInteraction;
            }
            catch
            {
                if (name != null) name = " '" + name + "'";
                else name = "";
                _errors.Add("Failed to import surface interaction" + name + ": " + (dataSet != null ? dataSet.ToRows() : ""));
                return null;
            }
        }
        // Amplitude
        private static AmplitudeTabular GetAmplitudeTabular(string[] dataSet)
        {
            //*Amplitude, name=Amp-1
            string amplitudeName = null;
            bool totalTime = false;
            double shiftX = 0;
            double shiftY = 0;
            try
            {
                string[] record1 = dataSet[0].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                string[] record2;
                //
                foreach (var rec in record1)
                {
                    record2 = rec.Split(_splitterEqual, StringSplitOptions.RemoveEmptyEntries);
                    if (record2.Length != 2) continue;
                    else if (record2[0].Trim().ToUpper() == "NAME") amplitudeName = record2[1].Trim();
                    else if (record2[0].Trim().ToUpper() == "TIME") totalTime = record2[1].ToUpper().Contains("TOTAL");
                    else if (record2[0].Trim().ToUpper() == "SHIFTX") shiftX = InpKeywordLine.ParseDouble(record2[1]);
                    else if (record2[0].Trim().ToUpper() == "SHIFTY") shiftY = InpKeywordLine.ParseDouble(record2[1]);
                }
                // Read amplitude points
                List<double> values = new List<double>();
                for (int i = 1; i < dataSet.Length; i++)
                {
                    record1 = dataSet[i].Split(_splitterComma, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var rec in record1)
                    {
                        if (rec.Trim().Length > 0) values.Add(InpKeywordLine.ParseDouble(rec));
                    }
                }
                if (values.Count % 2 != 0) throw new Exception("There is an odd number of values defined for the amplitude.");
                //
                int count = 0;
                double[][] timeAmplitude = new double[values.Count / 2][];
                foreach (var value in values)
                {
                    if (count % 2 == 0)
                    {
                        timeAmplitude[count / 2] = new double[] { value, 0 };
                    }
                    else
                    {
                        timeAmplitude[count / 2][1] = value;
                    }
                    count++;
                }
                //
                AmplitudeTabular amplitude = new AmplitudeTabular(amplitudeName, timeAmplitude);
                if (totalTime) amplitude.TimeSpan = AmplitudeTimeSpanEnum.TotalTime;
                if (shiftX != 0) amplitude.ShiftX = shiftX;
                if (shiftY != 0) amplitude.ShiftY = shiftY;
                //
                return amplitude;
            }
            catch
            {
                _errors.Add("Failed to import amplitude: " + dataSet.ToRows());
                return null;
            }
        }
        private static void MergeEdgeElements(Dictionary<int, FeElement> elements)
        {
            int[] key;
            FeElement[] elementsToRemove;
            List<FeElement> elementsToMerge;
            CompareIntArray comparer = new CompareIntArray();
            Dictionary<int[], List<FeElement>> nodeIdsElements = new Dictionary<int[], List<FeElement>>(comparer);
            foreach (var entry in elements)
            {
                if (entry.Value is FeElement1D edgeElement)
                {
                    key = edgeElement.NodeIds;
                    Array.Sort(key);
                    if (nodeIdsElements.TryGetValue(key, out elementsToMerge)) elementsToMerge.Add(edgeElement);
                    else nodeIdsElements.Add(key, new List<FeElement>() { edgeElement });
                }
            }
            //
            foreach (var entry in nodeIdsElements)
            {
                if (entry.Value.Count > 1)
                {
                    elementsToRemove = entry.Value.ToArray();
                    for (int i = 1; i < elementsToRemove.Length; i++)
                    {
                        elements.Remove(elementsToRemove[i].Id);
                    }
                }
            }
        }


        //  LINEAR ELEMENTS                                                                                                         
        private static LinearBeamElement GetLinearBeamElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1, 598, 1368
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(2, line, rows, out id, out nodeIds);
            //
            return new LinearBeamElement(id, nodeIds);
        }
        private static LinearTriangleElement GetLinearTriangleElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1, 598, 1368, 1306
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(3, line, rows, out id, out nodeIds);
            //
            return new LinearTriangleElement(id, nodeIds);
        }
        private static LinearQuadrilateralElement GetLinearQuadrilateralElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1, 598, 1368, 1306, 16
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(4, line, rows, out id, out nodeIds);
            //
            return new LinearQuadrilateralElement(id, nodeIds);
        }
        private static LinearTetraElement GetLinearTetraElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1, 598, 1368, 1306, 1291
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(4, line, rows, out id, out nodeIds);
            //
            return new LinearTetraElement(id, nodeIds);
        }
        private static LinearPyramidElement GetLinearPyramidElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1, 598, 1368, 1306, 1291, 3
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(5, line, rows, out id, out nodeIds);
            //
            return new LinearPyramidElement(id, nodeIds);
        }
        private static LinearWedgeElement GetLinearWedgeElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1,  132,  133,  495,  646,  647, 1009
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(6, line, rows, out id, out nodeIds);
            //
            return new LinearWedgeElement(id, nodeIds);
        }
        private static LinearHexaElement GetLinearHexaElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // 1, 598, 1368, 1306, 1291, 3, 4, 5, 6
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(8, line, rows, out id, out nodeIds);
            //
            return new LinearHexaElement(id, nodeIds);
        }


        //  PARABOLIC ELEMENTS                                                                                                      
        private static ParabolicBeamElement GetParabolicBeamElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = T3D3
            // 1, 598, 1368, 1306
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(3, line, rows, out id, out nodeIds);
            //
            return new ParabolicBeamElement(id, nodeIds);
        }
        private static ParabolicTriangleElement GetParabolicTriangleElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = S6
            // 1, 598, 1368, 1306, 1291, 15 ,16
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(6, line, rows, out id, out nodeIds);
            //
            return new ParabolicTriangleElement(id, nodeIds);
        }
        private static ParabolicQuadrilateralElement GetParabolicQuadrilateralElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = S8
            // 1, 5518, 5519, 4794, 5898, 19815, 19819, 19817, 19816
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(8, line, rows, out id, out nodeIds);
            //
            return new ParabolicQuadrilateralElement(id, nodeIds);
        }
        private static ParabolicTetraElement GetParabolicTetraElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = C3D10
            // 1,1,10,47,19,37,57,78,72,9,45
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(10, line, rows, out id, out nodeIds);
            //
            return new ParabolicTetraElement(id, nodeIds);
        }
        private static ParabolicPyramidElement GetParabolicPyramidElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = C3D13
            // 1,1,10,47,19,37,57,78,72,9,45,
            // 46,20,56
            int id;
            int[] gmshNodeIds;
            GetElementIdAndNodeIds(13, line, rows, out id, out gmshNodeIds);
            //
            int[] nodeIds = new int[gmshNodeIds.Length];
            Array.Copy(gmshNodeIds, nodeIds, 6);
            //
            nodeIds[8] = gmshNodeIds[6];
            nodeIds[9] = gmshNodeIds[7];
            nodeIds[6] = gmshNodeIds[8];
            //
            nodeIds[10] = gmshNodeIds[9];
            nodeIds[7] = gmshNodeIds[10];
            nodeIds[11] = gmshNodeIds[11];
            nodeIds[12] = gmshNodeIds[12];
            //
            return new ParabolicPyramidElement(id, nodeIds);
        }
        private static ParabolicWedgeElement GetParabolicWedgeElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = C3D15
            // 1,1,10,47,19,37,57,78,72,9,45,
            // 46,20,56,76,77
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(15, line, rows, out id, out nodeIds);
            //
            return new ParabolicWedgeElement(id, nodeIds);
        }
        private static ParabolicHexaElement GetParabolicHexaElement(ReadOnlySpan<char> line, InpLineReader rows)
        {
            // *ELEMENT, TYPE = C3D20R
            // 1,1,10,47,19,37,57,78,72,9,45,
            // 46,20,56,76,77,73,38,55,75,70
            int id;
            int[] nodeIds;
            GetElementIdAndNodeIds(20, line, rows, out id, out nodeIds);
            //
            return new ParabolicHexaElement(id, nodeIds);
        }
        private static void GetElementIdAndNodeIds(int numOfNodes, ReadOnlySpan<char> line, InpLineReader rows,
                                                   out int elementId, out int[] nodeIds)
        {
            elementId = 0;
            nodeIds = new int[numOfNodes];
            // The first field is the element id. Continue on subsequent lines until connectivity is complete.
            int count = -1;
            while (true)
            {
                foreach (Range field in line.SplitAny(FieldSeparators))
                {
                    ReadOnlySpan<char> value = line[field];
                    if (value.IsEmpty) continue;
                    if (count < 0) elementId = int.Parse(value);
                    else nodeIds[count] = int.Parse(value);
                    count++;
                }
                if (count == numOfNodes) return;
                if (rows == null) throw new InvalidDataException("Element requires a continuation row.");
                line = rows.ReadRow();
            }
        }
        //
        private static void CheckReadOptions(string line)
        {
            InpKeywordLine keywordLine = new InpKeywordLine(line);
            foreach (var entry in _readOptions)
            {
                if (InpKeywordLine.Normalize(entry.Key) != keywordLine.Keyword) continue;
                foreach (string option in keywordLine.GetOptionTextsExcept(entry.Value))
                    AddWarning("The option '" + option.Split('=')[0].Trim() + "' was not imported: " + line);
            }
        }
        internal static void AddError(string error)
        {
            Errors.Add(error);
            if (WriteDataToOutputStatic != null) WriteDataToOutputStatic(error);
        }
        internal static void AddWarning(string warning)
        {
            Warnings.Add(warning);
            if (WriteDataToOutputStatic != null) WriteDataToOutputStatic(warning);
        }










    }
}
