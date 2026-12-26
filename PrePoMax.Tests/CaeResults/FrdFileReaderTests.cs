// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.IO;
using CaeGlobals;
using CaeMesh;
using CaeResults;
using Xunit;

namespace PrePoMax.Tests
{
    public class FrdFileReaderTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Fact]
        public void Read_Heading()
        {
            FeResults results = Read();
            //
            Assert.Equal("TestHash", results.HashName);
            Assert.Equal("ThreeD", results.ModelSpace);
            Assert.Equal(new DateTime(2026, 12, 26, 23, 16, 5), results.DateTime);
            Assert.Equal(UnitSystemType.MM_TON_S_C, results.UnitSystem.UnitSystemType);
        }
        [Fact]
        public void ReadHeading_ReadsOnlyTheStart()
        {
            string hashName;
            string modelSpace;
            FrdFileReader.ReadHeading(TestFiles.GetFileName("Cube.frd"), out hashName, out modelSpace);
            //
            Assert.Equal("TestHash", hashName);
            Assert.Equal("ThreeD", modelSpace);
        }
        [Fact]
        public void Read_Mesh()
        {
            FeMesh mesh = Read().Mesh;
            //
            Assert.Equal(8, mesh.Nodes.Count);
            // A negative coordinate touches the node number
            Assert.Equal(new double[] { -1.5, 1, 1 }, mesh.Nodes[9].Coor);
            Assert.Equal(new int[] { 1, 2, 3, 4, 5, 6, 7, 9 }, Assert.IsType<LinearHexaElement>(mesh.Elements[1]).NodeIds);
            Assert.Equal(new int[] { 1 }, mesh.ElementSets["MATERIAL_STEEL"].Labels);
        }
        [Fact]
        public void Read_Displacements()
        {
            FeResults results = Read();
            //
            Assert.Equal(new float[] { -0.003f, 0.003f, 0 }, GetValues(results, "DISP", "U1", 1, 5, 6, 9));
            Assert.Equal(new float[] { 0.005f, 0.013f, 0.25f }, GetValues(results, "DISP", "ALL", 1, 5, 6, 9),
                         (x, y) => Math.Abs(x - y) < 1E-6f);
            Assert.Equal(0.5f, results.GetIncrementTime(1, 1));
        }
        [Fact]
        public void Read_Stresses_ComputesTheInvariants()
        {
            FeResults results = Read();
            // The shear components of the file are xy, yz and zx
            Assert.Equal(new float[] { 10, 0, 0 }, GetValues(results, "STRESS", "S12", 2, 2, 3, 4));
            Assert.Equal(new float[] { 0, 20, 0 }, GetValues(results, "STRESS", "S23", 2, 2, 3, 4));
            Assert.Equal(new float[] { 0, 0, 30 }, GetValues(results, "STRESS", "S13", 2, 2, 3, 4));
            // Tension, shear, hydrostatic pressure and compression
            float[] expected = new float[] { 100, 10 * (float)Math.Sqrt(3), 0, 100 };
            Assert.Equal(expected, GetValues(results, "STRESS", "MISES", 2, 1, 2, 5, 6), (x, y) => Math.Abs(x - y) < 1E-4f);
            expected = new float[] { 100, 50, -100 };
            Assert.Equal(expected, GetValues(results, "STRESS", "SGN_MAX_ABS_PRI", 2, 1, 5, 6),
                         (x, y) => Math.Abs(x - y) < 1E-4f);
        }
        [Fact]
        public void Read_FileWithoutElements_ReturnsNull()
        {
            using (TemporaryFolder folder = new TemporaryFolder())
            {
                string fileName = folder.GetFileName("Empty.frd");
                File.WriteAllText(fileName, "    1C" + Environment.NewLine + " 9999" + Environment.NewLine);
                Assert.Null(FrdFileReader.Read(fileName));
            }
        }
        private static FeResults Read()
        {
            return FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
        }
        private static float[] GetValues(FeResults results, string fieldName, string component, int incrementId,
                                         params int[] nodeIds)
        {
            return results.GetValues(results.GetFieldData(fieldName, component, 1, incrementId), nodeIds);
        }
    }
}
