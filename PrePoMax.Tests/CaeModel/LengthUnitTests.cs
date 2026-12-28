// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeModel;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PrePoMax.Tests
{
    public class LengthUnitTests : StaticStateTest
    {
        [Theory]
        [InlineData(1)]
        [InlineData(1E-3)]
        [InlineData(1E-6)]
        public void TriDist_FaceAboveVertex_IsTheSameInAnyUnit(double scale)
        {
            double[][] face = Scale(scale, new double[] { -1, -1, 0 }, new double[] { 1, -1, 0 }, new double[] { 0, 1, 0 });
            double[][] tip = Scale(scale, new double[] { 0, 0, 0.1 }, new double[] { 1, 0, 1 }, new double[] { 0, 1, 1 });
            double[] p = new double[3];
            double[] q = new double[3];
            //
            Assert.Equal(0.1 * scale, Geometry.TriDist(ref p, ref q, face, tip, false), 1E-9 * scale);
            Assert.Equal(0.1 * scale, Geometry.TriDist(ref p, ref q, tip, face, false), 1E-9 * scale);
        }
        [Theory]
        [InlineData(1)]
        [InlineData(1E-3)]
        [InlineData(1E-6)]
        public void InitialAngularVelocity_NodesAtAndNearTheAxis_MoveAroundIt(double scale)
        {
            InitialAngularVelocity velocity = new InitialAngularVelocity("W", "Set", RegionTypeEnum.NodeSetName,
                                                                         new double[] { 0, 0, 0 }, new double[] { 0, 0, 2 },
                                                                         100, false);
            Dictionary<int, double[]> coor = new Dictionary<int, double[]>
            {
                { 1, new double[] { 0, 0, 5 * scale } },
                { 2, new double[] { 0.01 * scale, 0, 5 * scale } },
                { 3, new double[] { 0, 10 * scale, 0 } }
            };
            Dictionary<int, double[]> velocities;
            velocity.GetTranslationalVelocities(coor, out velocities);
            //
            Assert.Equal(new int[] { 1, 2, 3 }, velocities.Keys.OrderBy(id => id));
            Assert.All(velocities[1], component => Assert.Equal(0, component));
            Assert.Equal(1 * scale, velocities[2][1], 1E-9 * scale);
            Assert.Equal(-1000 * scale, velocities[3][0], 1E-9 * scale);
        }
        [Theory]
        [InlineData(1)]
        [InlineData(1E-3)]
        [InlineData(1E-6)]
        public void HydrostaticPressure_PointsAtDifferentDepths_AreAccepted(double scale)
        {
            HydrostaticPressure pressure = new HydrostaticPressure("P", "S", RegionTypeEnum.SurfaceName,
                                                                   new double[] { 0, 0, 0 },
                                                                   new double[] { 0, 0, 0.5 * scale }, 0, 0, 1, 0, 1,
                                                                   false, false, 0);
            Assert.True(pressure.IsProperlyDefined(out _));
            pressure.Z2.SetEquationFromValue(0);
            pressure.X2.SetEquationFromValue(scale);
            Assert.False(pressure.IsProperlyDefined(out _));
        }
        [Fact]
        public void PropertyEquations_SmallConstant_FollowsItsParameter()
        {
            ModelProperties properties = new ModelProperties();
            properties.StefanBoltzmann = 5.67E-11;
            EquationContainer equation = new EquationContainer(typeof(StringDoubleConverter), 0);
            equation.SetEquation("=5.6*10^-11");
            properties.PropertyEquations.SetEquation(nameof(ModelProperties.StefanBoltzmann), equation);
            properties.PropertyEquations.CheckEquations(properties);
            //
            Assert.Equal(5.6E-11, properties.StefanBoltzmann, 1E-20);
        }
        private static double[][] Scale(double scale, params double[][] points)
        {
            return points.Select(point => point.Select(value => value * scale).ToArray()).ToArray();
        }
    }
}
