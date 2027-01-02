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
using CaeMesh;
using Xunit;

namespace PrePoMax.Tests
{
    public class BoundingBoxTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void IncludeCoor_GrowsFromEmpty()
        {
            BoundingBox box = new BoundingBox();
            box.IncludeCoor(new double[] { 1, 2, 3 });
            box.IncludeCoor(new double[] { -1, 5, 3 });
            box.IncludeNode(new FeNode(1, 0, 0, 7));
            //
            Assert.Equal(new double[] { -1, 1, 0, 5, 3, 7 }, GetBounds(box));
            Assert.Equal(new double[] { 0, 2.5, 5 }, box.GetCenter());
            Assert.Equal(40, box.GetVolume());
        }
        [Fact]
        public void IncludeCoors_FallingValues_AreAllIncluded()
        {
            BoundingBox box = new BoundingBox();
            box.IncludeCoors(new double[][] { new double[] { 3, 3, 3 }, new double[] { 2, 2, 2 }, new double[] { 1, 1, 1 } });
            Assert.Equal(new double[] { 1, 3, 1, 3, 1, 3 }, GetBounds(box));
        }
        [Fact]
        public void IncludeBox_Null_ChangesNothing()
        {
            BoundingBox box = GetBox(0, 1);
            box.IncludeBox(null);
            box.IncludeBox(GetBox(2, 3));
            Assert.Equal(new double[] { 0, 3, 0, 3, 0, 3 }, GetBounds(box));
        }
        [Fact]
        public void Sizes_OfABox()
        {
            BoundingBox box = new BoundingBox(new double[] { 0, 2, 0, 3, 0, 6 });
            //
            Assert.Equal(2, box.GetXSize());
            Assert.Equal(3, box.GetYSize());
            Assert.Equal(6, box.GetZSize());
            Assert.Equal(7, box.GetDiagonal());
        }
        [Fact]
        public void ScaleInflateAndOffset_KeepTheCenter()
        {
            BoundingBox box = GetBox(0, 2);
            box.Scale(2);
            Assert.Equal(new double[] { -1, 3, -1, 3, -1, 3 }, GetBounds(box));
            box.Inflate(-1);
            Assert.Equal(new double[] { 0, 2, 0, 2, 0, 2 }, GetBounds(box));
            box.AddOffset(new double[] { 1, 2, 3 });
            Assert.Equal(new double[] { 1, 3, 2, 4, 3, 5 }, GetBounds(box));
            box.RemoveOffset(new double[] { 1, 2, 3 });
            Assert.Equal(new double[] { 0, 2, 0, 2, 0, 2 }, GetBounds(box));
        }
        [Fact]
        public void Intersects_TouchingAndDistantBoxes()
        {
            BoundingBox box = GetBox(0, 1);
            //
            Assert.True(box.Intersects(GetBox(1, 2)));
            Assert.False(box.Intersects(GetBox(1.1, 2.1)));
            Assert.True(box.Intersects(GetBox(1.1, 2.1), 0.1));
            Assert.True(box.Intersects(new List<BoundingBox> { GetBox(5, 6), GetBox(0.5, 0.6) }));
            Assert.Equal(new double[] { 0.5, 1, 0.5, 1, 0.5, 1 }, GetBounds(box.GetIntersection(GetBox(0.5, 3))));
        }
        [Fact]
        public void OutsideDistances()
        {
            BoundingBox box = GetBox(0, 1);
            //
            Assert.Equal(0, box.MinOutsideDistance2(new double[] { 0.5, 0.5, 0.5 }));
            Assert.Equal(25, box.MinOutsideDistance2(new double[] { 4, 5, 0.5 }));
            Assert.Equal(25, box.MinOutsideDistance2(new double[] { -3, -4, 0.5 }));
            Assert.Equal(4, box.MaxOutsideAxialDistance(new double[] { 4, 5, 0.5 }));
            Assert.Equal(16 + 25, box.MaxOutsideDistance2(new double[] { 4, 5, 0.5 }));
        }
        [Fact]
        public void TestBoundsAgainstFrustum_OnePlane()
        {
            double[][] planes = new double[][] { new double[] { 0.5, 0, 0, 1, 0, 0 } };
            //
            Assert.Equal(FrustumBoxResultEnum.Inside, GetBox(0, 0.4).TestBoundsAgainstFrustum(planes));
            Assert.Equal(FrustumBoxResultEnum.Intersecting, GetBox(0, 1).TestBoundsAgainstFrustum(planes));
            Assert.Equal(FrustumBoxResultEnum.Outside, GetBox(0.6, 1).TestBoundsAgainstFrustum(planes));
        }
        [Fact]
        public void GetProjection_OnADiagonal()
        {
            double min;
            double max;
            double component = 1 / Math.Sqrt(2);
            GetBox(0, 1).GetProjection(new double[] { component, -component, 0 }, out min, out max);
            //
            Assert.Equal(-component, min, 12);
            Assert.Equal(component, max, 12);
        }
        [Fact]
        public void ThinBoxes()
        {
            BoundingBox plate = new BoundingBox(new double[] { 0, 10, 0, 10, 0, 0 });
            //
            Assert.True(plate.Is2D());
            Assert.True(plate.IsThinnInAnyDirection());
            Assert.False(GetBox(0, 1).IsThinnInAnyDirection());
            plate.InflateIfThinn(0.1);
            Assert.False(plate.Is2D());
        }
        [Fact]
        public void DeepCopy_IsIndependent()
        {
            BoundingBox box = GetBox(0, 1);
            box.Tag = new int[] { 1 };
            BoundingBox copy = box.DeepCopy();
            ((int[])box.Tag)[0] = 2;
            box.Inflate(1);
            //
            Assert.True(copy.IsEqualInSize(GetBox(0, 1)));
            Assert.False(copy.IsEqualInSize(box));
            Assert.Equal(new int[] { 1 }, copy.Tag);
        }
        [Fact]
        public void VolumeComparer_SortsTheLargestFirst()
        {
            BoundingBox small = GetBox(0, 1);
            BoundingBox large = GetBox(0, 2);
            BoundingBox[] boxes = new BoundingBox[] { small, large };
            Array.Sort(boxes, new BoundingBoxVolumeComparer());
            Assert.Same(large, boxes[0]);
        }
        [Fact]
        public void GetExplodedBBOffsets_SeparatesOverlappingBoxesInOneDirection()
        {
            BoundingBox[] boxes = new BoundingBox[] { GetBox(0, 4), GetBox(3, 5) };
            double[][] offsets = BoundingBox.GetExplodedBBOffsets(1, 1, new BoundingBox[] { GetBox(0, 4), GetBox(3, 5) });
            //
            Assert.Equal(new double[] { 0, 0, 0 }, offsets[0]);
            Assert.True(offsets[1][0] > 1);
            Assert.Equal(0, offsets[1][1]);
            Assert.Equal(0, offsets[1][2]);
            boxes[1].AddOffset(offsets[1]);
            Assert.False(boxes[0].Intersects(boxes[1]));
        }
        private static BoundingBox GetBox(double min, double max)
        {
            return new BoundingBox(new double[] { min, max, min, max, min, max });
        }
        private static double[] GetBounds(BoundingBox box)
        {
            return new double[] { box.MinX, box.MaxX, box.MinY, box.MaxY, box.MinZ, box.MaxZ };
        }
    }
}
