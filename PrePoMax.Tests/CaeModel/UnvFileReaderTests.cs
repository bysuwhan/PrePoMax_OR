// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeMesh;
using FileInOut.Input;
using Xunit;

namespace PrePoMax.Tests
{
    public class UnvFileReaderTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Fact]
        public void Read_ReturnsNodesElementsAndGroups()
        {
            FeMesh mesh = UnvFileReader.Read(TestFiles.GetFileName("Tetrahedra.unv"), ElementsToImport.All);
            //
            Assert.Equal(5, mesh.Nodes.Count);
            // The coordinates are written with the exponent D
            Assert.Equal(new double[] { 0, 10, 0 }, mesh.Nodes[3].Coor);
            Assert.Equal(new int[] { 1, 2, 3 }, Assert.IsType<LinearTriangleElement>(mesh.Elements[1]).NodeIds);
            Assert.Equal(new int[] { 2, 3, 4, 5 }, Assert.IsType<LinearTetraElement>(mesh.Elements[12]).NodeIds);
            Assert.Equal(new int[] { 1, 2, 3 }, mesh.NodeSets["Fixed_nodes"].Labels);
            Assert.Equal(new int[] { 12 }, mesh.ElementSets["Body"].Labels);
        }
        [Fact]
        public void Read_ComputesTheVolumeOfThePart()
        {
            FeMesh mesh = UnvFileReader.Read(TestFiles.GetFileName("Tetrahedra.unv"), ElementsToImport.Solid);
            BasePart part = Assert.Single(mesh.Parts).Value;
            // 1000 / 6 + 1000 / 3
            Assert.Equal(500, part.MassProperties.Volume, 6);
        }
        [Fact]
        public void Read_OnlySolids_DropsTheShells()
        {
            FeMesh mesh = UnvFileReader.Read(TestFiles.GetFileName("Tetrahedra.unv"), ElementsToImport.Solid);
            Assert.Equal(new int[] { 11, 12 }, mesh.Elements.Keys);
        }
        [Fact]
        public void Read_MissingFile_ReturnsNull()
        {
            Assert.Null(UnvFileReader.Read(TestFiles.GetFileName("Missing.unv"), ElementsToImport.All));
        }
    }
}
