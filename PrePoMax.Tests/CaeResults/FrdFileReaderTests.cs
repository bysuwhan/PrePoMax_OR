// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Globalization;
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
        public void Read_UsesTheDeclaredComponentNamesForRotationsAndInvariants()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Reordered.frd");
            string[] lines = File.ReadAllLines(TestFiles.GetFileName("Cube.frd"));
            int first = Array.FindIndex(lines, line => line.StartsWith(" -5  D1 "));
            (lines[first], lines[first + 1]) = (lines[first + 1], lines[first]);
            first = Array.FindIndex(lines, line => line.StartsWith(" -5  SXX "));
            (lines[first], lines[first + 3]) = (lines[first + 3], lines[first]);
            File.WriteAllLines(path, lines);
            FeResults results = FrdFileReader.Read(path);
            //
            // The first stress column now describes shear, and the fourth one is normal stress.
            Assert.Equal(new float[] { 100, 0 }, GetValues(results, "STRESS", "S12", 2, 1, 2));
            Assert.Equal(new float[] { 0, 10 }, GetValues(results, "STRESS", "S11", 2, 1, 2));
            Assert.Equal(new float[] { 100 * (float)Math.Sqrt(3), 10 }, GetValues(results, "STRESS", "MISES", 2, 1, 2),
                         (x, y) => Math.Abs(x - y) < 1E-4f);
            Assert.Equal(new float[] { 200, 10 }, GetValues(results, "STRESS", "TRESCA", 2, 1, 2));
            Assert.Equal(new float[] { -0.004f }, GetValues(results, "DISP", "U1", 1, 5));
            Assert.Equal(new string[] { "ALL", "U1", "U2", "U3" }, results.GetFieldComponentNames("DISP"));
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Read_RejectsMissingDeclaredDataInAClosedField(bool missingNode)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Incomplete.frd");
            string[] lines = File.ReadAllLines(TestFiles.GetFileName("Cube.frd"));
            int last = Array.FindIndex(lines, line => line.StartsWith(" -1         9 0.00000E+00"));
            // The final -3 still closes the field, so this is not the solver's in-progress last block.
            lines[last] = missingNode ? "" : lines[last].Substring(0, 37);
            File.WriteAllLines(path, lines);
            CaeException error = Assert.Throws<CaeException>(() => FrdFileReader.Read(path));
            Assert.Contains("DISP", error.Message);
        }
        [Theory]
        [InlineData(1)]
        [InlineData(8)]
        public void Read_RejectsRepeatedOrUnknownNodesEvenWhenTheFieldHasTheDeclaredLength(int nodeId)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("WrongNode.frd");
            string[] lines = File.ReadAllLines(TestFiles.GetFileName("Cube.frd"));
            int first = Array.FindIndex(lines, line => line.StartsWith(" -5  D1 ")) + 4;
            int last = Array.FindIndex(lines, first, line => line.StartsWith(" -3")) - 1;
            lines[last] = " -1" + nodeId.ToString().PadLeft(10) + lines[last].Substring(13);
            File.WriteAllLines(path, lines);
            CaeException error = Assert.Throws<CaeException>(() => FrdFileReader.Read(path));
            Assert.Contains("DISP", error.Message);
            Assert.Contains(nodeId.ToString(), error.Message);
        }
        [Fact]
        public void Read_KeepsSparseRowsAndSkipsTheDeclaredDerivedColumn()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Sparse.frd");
            string[] lines = File.ReadAllLines(TestFiles.GetFileName("Cube.frd"));
            int header = Array.FindIndex(lines, line => line.StartsWith("  100CL"));
            lines[header] = lines[header].Remove(35, 1).Insert(35, "7");
            int first = Array.FindIndex(lines, line => line.StartsWith(" -5  D1 "));
            string derived = lines[first + 3];
            Array.Copy(lines, first, lines, first + 1, 3);
            lines[first] = derived;
            lines[first + 4] = "";
            File.WriteAllLines(path, lines);
            FeResults results = FrdFileReader.Read(path);
            Assert.Equal(new float[] { 0, -0.003f }, GetValues(results, "DISP", "U1", 1, 1, 5));
            Assert.Equal(new float[] { 0.25f }, GetValues(results, "DISP", "ALL", 1, 9));
        }
        [Fact]
        public void Read_ThreeDigitExponentsWithOnlyPositiveCoordinates_KeepTheNegativeFieldValues()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Variable.frd");
            string[] lines = File.ReadAllLines(TestFiles.GetFileName("Cube.frd"));
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (!line.StartsWith(" -1 ") || line.Length < 49) continue;
                // Mirror the negative coordinate so every node record has the same width.
                line = line.Replace("-1.50000E+00", " 1.50000E+00");
                lines[i] = line.Substring(0, 13);
                for (int j = 13; j < line.Length; j += 12)
                {
                    double value = double.Parse(line.Substring(j, 12), CultureInfo.InvariantCulture);
                    lines[i] += value.ToString("E5", CultureInfo.InvariantCulture);
                }
            }
            File.WriteAllLines(path, lines);
            FeResults results = FrdFileReader.Read(path);
            Assert.Equal(new float[] { -0.003f }, GetValues(results, "DISP", "U1", 1, 5));
            Assert.Equal(new float[] { -0.004f }, GetValues(results, "DISP", "U2", 1, 5));
            Assert.Equal(new float[] { -100 }, GetValues(results, "STRESS", "S11", 2, 6));
            Assert.Equal(new float[] { 100 }, GetValues(results, "STRESS", "MISES", 2, 6));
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
