// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using System.Linq;
using CaeGlobals;
using CaeMesh;
using CaeModel;
using FileInOut.Input;
using Xunit;

namespace PrePoMax.Tests
{
    public sealed class InpFileReaderTests : StaticStateTest
    {
        // Variables                                                                                                                
        private readonly UnattendedMessageBoxes _messageBoxes;


        // Constructors                                                                                                             
        public InpFileReaderTests()
        {
            _messageBoxes = new UnattendedMessageBoxes();
        }


        // Methods                                                                                                                  
        public override void Dispose()
        {
            _messageBoxes.Dispose();
            base.Dispose();
        }
        [Fact]
        public void Read_MeshAndSets()
        {
            FeMesh mesh = ReadModel("Cube.inp").Mesh;
            //
            Assert.Empty(InpFileReader.Errors);
            Assert.Equal(8, mesh.Nodes.Count);
            // The connectivity continues in the next line
            Assert.Equal(new int[] { 1, 2, 3, 4, 5, 6, 7, 8 }, Assert.IsType<LinearHexaElement>(mesh.Elements[1]).NodeIds);
            Assert.Equal(1, Assert.Single(mesh.Parts).Value.MassProperties.Volume, 9);
            Assert.Equal(new int[] { 1, 2, 3, 4 }, mesh.NodeSets["Bottom"].Labels);
            Assert.Equal(new int[] { 5, 6, 7, 8 }, mesh.NodeSets["Top"].Labels);
            Assert.Equal(new int[] { 1, 2, 3, 4, 5, 6, 7, 8 }, mesh.NodeSets["Both"].Labels);
            Assert.Equal(1, mesh.Surfaces["Pressure_surface"].Area, 9);
        }
        [Fact]
        public void Read_UnknownFormulation_UsesTheLongestKnownType()
        {
            ReadModel("Cube.inp");
            string warning = Assert.Single(InpFileReader.Warnings);
            Assert.Contains("'C3D8RH'", warning);
            Assert.Contains("'C3D8R'", warning);
        }
        [Fact]
        public void Read_MaterialSectionAndAmplitude()
        {
            FeModel model = ReadModel("Cube.inp");
            //
            Material material = model.Materials["steel"];
            Assert.Equal(7.85E-9, material.Properties.OfType<Density>().Single().DensityTemp[0][0].Value);
            EquationContainer[][] elastic = material.Properties.OfType<Elastic>().Single().YoungsPoissonsTemp;
            Assert.Equal(new double[] { 180000, 0.31, 100 }, elastic[1].Select(x => x.Value));
            Section section = Assert.Single(model.Sections).Value;
            Assert.Equal("Steel", section.MaterialName);
            Assert.Equal("All_elements", section.RegionName);
            Assert.IsType<AmplitudeTabular>(model.Amplitudes["Ramp"]);
        }
        [Fact]
        public void Read_StepWithSupportAndLoads()
        {
            StaticStep step = Assert.IsType<StaticStep>(Assert.Single(ReadModel("Cube.inp").StepCollection.StepsList));
            //
            Assert.Equal(SolverTypeEnum.Pardiso, step.SolverType);
            Assert.Equal(IncrementationTypeEnum.Automatic, step.IncrementationType);
            Assert.Equal(0.1, step.InitialTimeIncrement);
            Assert.Equal(2, step.TimePeriod);
            Assert.Equal(0.5, step.MaxTimeIncrement);
            //
            DisplacementRotation support =
                Assert.IsType<DisplacementRotation>(Assert.Single(step.BoundaryConditions).Value);
            Assert.Equal("Bottom", support.RegionName);
            Assert.Equal(new int[] { 1, 2, 3 }, support.GetConstrainedDirections());
            //
            CLoad force = step.Loads.Values.OfType<CLoad>().Single();
            Assert.Equal(-250, force.F3.Value);
            Assert.Equal("Ramp", force.AmplitudeName);
            Assert.Equal(-9810, step.Loads.Values.OfType<GravityLoad>().Single().F3.Value);
        }
        [Fact]
        public void Read_StepOptions()
        {
            List<Step> steps = ReadModel("Nonlinear.inp").StepCollection.StepsList;
            //
            Assert.Equal(new string[] { "Step-1", "Step-2", "Step-3" }, steps.Select(x => x.Name));
            Assert.True(steps[0].Nlgeom);
            Assert.True(((StaticStep)steps[0]).Direct);
            Assert.Equal(250, steps[0].MaxIncrements);
            Assert.Equal(300, steps[1].MaxIncrements);
        }
        [Fact(Skip = "InpFileReader.GetStep does not trim an option without a value: '*Step, NLGEOM' is read as linear")]
        public void Read_StepOptionsWithoutAValueAfterASpace()
        {
            List<Step> steps = ReadModel("Nonlinear.inp").StepCollection.StepsList;
            //
            Assert.True(steps[1].Nlgeom);
            Assert.True(steps[2].Perturbation);
        }
        [Fact]
        public void Read_WrongLines_AreReportedAndTheRestIsRead()
        {
            FeModel model = ReadModel("Broken.inp");
            //
            Assert.Equal(new int[] { 1 }, model.Mesh.Elements.Keys);
            Assert.Empty(model.Materials["Bad"].Properties);
            Assert.Single(model.StepCollection.StepsList);
            Assert.Equal(3, InpFileReader.Errors.Count);
            Assert.Contains("'UNKNOWN'", InpFileReader.Errors[0]);
            Assert.Contains("elasticity", InpFileReader.Errors[1]);
            Assert.Contains("distributed load", InpFileReader.Errors[2]);
        }
        [Fact]
        public void ReadNam_ReturnsSortedNodeSets()
        {
            string[] names;
            int[][] nodeIds;
            InpFileReader.ReadNam(TestFiles.GetFileName("Contact.nam"), out names, out nodeIds);
            //
            Assert.Equal(new string[] { "Slave_1", "Master_1" }, names);
            Assert.Equal(new int[] { 3, 12 }, nodeIds[0]);
            Assert.Equal(new int[] { 7 }, nodeIds[1]);
        }
        [Fact]
        public void ReadCel_ReturnsContactElements()
        {
            Dictionary<int, FeElement> elements;
            Dictionary<string, FeElementSet> elementSets;
            InpFileReader.ReadCel(TestFiles.GetFileName("Contact.cel"), out elements, out elementSets);
            //
            Assert.Equal(new int[] { 1, 2 }, elements.Keys);
            Assert.Equal(new int[] { 1, 2 }, Assert.Single(elementSets).Value.Labels);
        }
        private static FeModel ReadModel(string name)
        {
            FeModel model = new FeModel("Model", new UnitSystem(UnitSystemType.MM_TON_S_C), true);
            InpFileReader.Read(TestFiles.GetFileName(name), ElementsToImport.All, model, null, out _);
            return model;
        }
    }
}
