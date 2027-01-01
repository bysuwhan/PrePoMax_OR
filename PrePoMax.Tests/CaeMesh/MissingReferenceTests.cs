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
using Xunit;

namespace PrePoMax.Tests
{
    public class MissingReferenceTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void DeletedPart_KeepsTheOtherIds()
        {
            FeMesh mesh = CreateMesh();
            LocalMeshSize item = AddItem(mesh, GetIdsNode(vtkSelectOperation.None, GetFaceId(mesh, "A"), GetFaceId(mesh, "B")));
            int keptId = GetFaceId(mesh, "B");
            DeletePart(mesh, "A");
            //
            Assert.True(item.Valid);
            Assert.Equal(new int[] { keptId }, item.CreationIds);
            Assert.Equal(new int[] { keptId }, ((SelectionNodeIds)item.CreationData.Nodes.Single()).ItemIds);
            Assert.True(item.CreationData.IsGeometryBased());
        }
        [Fact]
        public void DeletedPart_KeepsThePicksOfTheOtherParts()
        {
            FeMesh mesh = CreateMesh();
            LocalMeshSize item = AddItem(mesh, GetPick(mesh, vtkSelectOperation.None, "A"),
                                         GetPick(mesh, vtkSelectOperation.Add, "B"));
            SelectionNode keptPick = item.CreationData.Nodes[1];
            DeletePart(mesh, "A");
            //
            SelectionNodeMouse pick = (SelectionNodeMouse)item.CreationData.Nodes.Single();
            Assert.Equal(((SelectionNodeMouse)keptPick).PickedPoint, pick.PickedPoint);
            Assert.Equal(new int[] { GetFaceId(mesh, "B") }, item.CreationIds);
        }
        [Fact]
        public void DeletedPart_PickOfUnknownPart_KeepsTheIds()
        {
            FeMesh mesh = CreateMesh();
            SelectionNodeMouse pick = new SelectionNodeMouse(new double[] { 0, 0, 0 }, null, null, false,
                                                             vtkSelectOperation.Add, null, null,
                                                             vtkSelectBy.GeometrySurface, 30);
            LocalMeshSize item = AddItem(mesh, GetPick(mesh, vtkSelectOperation.None, "A"), pick);
            DeletePart(mesh, "A");
            //
            Assert.Equal(new int[] { GetFaceId(mesh, "B") },
                         ((SelectionNodeIds)item.CreationData.Nodes.Single()).ItemIds);
        }
        [Fact]
        public void DeletedPart_AreaPickLosesOnlyThatPart()
        {
            FeMesh mesh = CreateMesh();
            int[] partIds = new int[] { mesh.Parts["A"].PartId, mesh.Parts["B"].PartId };
            double[][] offsets = new double[][] { new double[] { 1, 0, 0 }, new double[] { 2, 0, 0 } };
            SelectionNodeMouse area = new SelectionNodeMouse(null, null, new double[6][], false, vtkSelectOperation.None,
                                                             partIds, offsets, vtkSelectBy.GeometrySurface, 30);
            LocalMeshSize item = AddItem(mesh, area);
            DeletePart(mesh, "A");
            //
            SelectionNodeMouse kept = (SelectionNodeMouse)item.CreationData.Nodes.Single();
            Assert.Equal(new int[] { partIds[1] }, kept.PartIds);
            Assert.Equal(new double[] { 2, 0, 0 }, kept.PartOffsets.Single());
        }
        [Fact]
        public void DeletedLastPart_MakesTheItemInvalid()
        {
            FeMesh mesh = CreateMesh();
            LocalMeshSize item = AddItem(mesh, GetIdsNode(vtkSelectOperation.None, GetFaceId(mesh, "A")));
            DeletePart(mesh, "A");
            //
            Assert.False(item.Valid);
            Assert.Empty(item.CreationIds);
            Assert.Single(item.MissingReferences);
        }
        [Fact]
        public void MissingReference_HoldsTheOutlineOfTheFace()
        {
            FeMesh mesh = CreateMesh();
            LocalMeshSize item = AddItem(mesh, GetIdsNode(vtkSelectOperation.None, GetFaceId(mesh, "A"), GetFaceId(mesh, "B")));
            mesh.Parts["A"].Offset = new double[] { 5, 0, 0 };
            int lostId = GetFaceId(mesh, "A");
            DeletePart(mesh, "A");
            //
            MissingReference missing = item.DeepClone().MissingReferences.Single();
            Assert.Equal("A", missing.PartName);
            Assert.Equal(lostId, missing.GeometryId);
            Assert.Equal(2, missing.Faces.Cells.CellNodeIds.Length);
            Assert.Equal(4, missing.Edges.Cells.CellNodeIds.Length);
            Assert.Equal(-5, missing.Faces.Nodes.Coor.Min(coor => coor[0]));
        }
        [Fact]
        public void MergeGeometry_NumbersTheNodesOneAfterAnother()
        {
            FeMesh mesh = CreateMesh();
            LocalMeshSize item = AddItem(mesh, GetIdsNode(vtkSelectOperation.None, GetFaceId(mesh, "A"), GetFaceId(mesh, "B")));
            mesh.AddMissingReferencesToMeshSetupItems(new string[] { "A", "B" });
            PartExchangeData merged = MissingReference.MergeGeometry(item.MissingReferences.Select(x => x.Faces));
            //
            Assert.Equal(4, merged.Cells.CellNodeIds.Length);
            Assert.Equal(Enumerable.Range(0, 8), merged.Cells.CellNodeIds.SelectMany(x => x).Distinct().OrderBy(x => x));
            Assert.Null(MissingReference.MergeGeometry(new PartExchangeData[] { null }));
        }
        //
        private static FeMesh CreateMesh()
        {
            Dictionary<int, FeNode> nodes = new Dictionary<int, FeNode>();
            Dictionary<int, FeElement> elements = new Dictionary<int, FeElement>();
            for (int i = 0; i < 2; i++)
            {
                int n = 4 * i;
                double x = 10 * i;
                nodes.Add(n + 1, new FeNode(n + 1, x, 0, 0));
                nodes.Add(n + 2, new FeNode(n + 2, x + 1, 0, 0));
                nodes.Add(n + 3, new FeNode(n + 3, x + 1, 1, 0));
                nodes.Add(n + 4, new FeNode(n + 4, x, 1, 0));
                elements.Add(2 * i + 1, new LinearTriangleElement(2 * i + 1, new int[] { n + 1, n + 2, n + 3 }));
                elements.Add(2 * i + 2, new LinearTriangleElement(2 * i + 2, new int[] { n + 1, n + 3, n + 4 }));
            }
            FeMesh mesh = new FeMesh(nodes, elements, MeshRepresentation.Geometry);
            BasePart[] parts = mesh.Parts.Values.OrderBy(part => part.NodeLabels.Min()).ToArray();
            mesh.Parts.Clear();
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i].Name = i == 0 ? "A" : "B";
                mesh.Parts.Add(parts[i].Name, parts[i]);
            }
            return mesh;
        }
        private static int GetFaceId(FeMesh mesh, string partName)
        {
            return FeMesh.GetGeometryId(0, (int)GeometryType.ShellFrontSurface, mesh.Parts[partName].PartId);
        }
        private static SelectionNodeIds GetIdsNode(vtkSelectOperation operation, params int[] ids)
        {
            return new SelectionNodeIds(operation, false, ids, true);
        }
        private static SelectionNodeMouse GetPick(FeMesh mesh, vtkSelectOperation operation, string partName)
        {
            BasePart part = mesh.Parts[partName];
            return new SelectionNodeMouse(mesh.Nodes[part.NodeLabels[0]].Coor.ToArray(), null, null, false, operation,
                                          new int[] { part.PartId }, null, vtkSelectBy.GeometrySurface, 30);
        }
        private static LocalMeshSize AddItem(FeMesh mesh, params SelectionNode[] selectionNodes)
        {
            LocalMeshSize item = new LocalMeshSize("Size");
            item.CreationIds = new int[] { GetFaceId(mesh, "A"), GetFaceId(mesh, "B") };
            if (selectionNodes.Length == 1 && selectionNodes[0] is SelectionNodeIds nodeIds)
                item.CreationIds = nodeIds.ItemIds.ToArray();
            item.CreationData = new Selection();
            item.CreationData.SelectItem = vtkSelectItem.Geometry;
            foreach (var selectionNode in selectionNodes) item.CreationData.Add(selectionNode);
            mesh.MeshSetupItems.Add(item.Name, item);
            return item;
        }
        private static void DeletePart(FeMesh mesh, string partName)
        {
            mesh.AddMissingReferencesToMeshSetupItems(new string[] { partName });
            mesh.RemoveParts(new string[] { partName }, out _, false);
        }
    }
}
