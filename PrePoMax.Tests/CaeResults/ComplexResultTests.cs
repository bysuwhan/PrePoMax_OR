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
using CaeGlobals;
using CaeMesh;
using CaeResults;
using Xunit;

namespace PrePoMax.Tests
{
    public class ComplexResultTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData(1E-200)]
        [InlineData(1E200)]
        public void PrincipalRange_RescalingPreservesTheDifferenceBetweenAdjacentDoubles(double pressure)
        {
            double next = Math.BitIncrement(pressure);
            double difference = next - pressure;
            // The yz block has roots next +/- difference / 4. The minimum is the first diagonal entry.
            Tools.GetPrincipalValuesFromMatrix(pressure, next, next, 0, difference / 4, 0,
                                               out _, out _, out _, out double range);
            Assert.Equal(1.25, range / difference, 12);
        }
        [Theory]
        [InlineData(ResultFieldValueModeEnum.Direct, 0.4608)]
        [InlineData(ResultFieldValueModeEnum.ComplexMagnitude, 1.030380124)]
        [InlineData(ResultFieldValueModeEnum.ComplexPhase, 63.43494882)]
        public void RotatedCopy_PreservesShearUnderPressureAndReturnsTheSameRange(ResultFieldValueModeEnum mode, double expected)
        {
            float[][] Tensor(float pressure, float shear)
            {
                return new float[][]
                {
                    new float[] { pressure }, new float[] { pressure }, new float[] { pressure },
                    new float[] { shear }, new float[] { 0 }, new float[] { 0 }
                };
            }
            ResultFieldExchangeData field = new ResultFieldExchangeData();
            field.Type = ResultFieldTypeEnum.SymmetricTensor;
            field.ComponentIndex = 5;
            field.ValueMode = mode;
            field.ComponentValues = Tensor(1E18f, 1);
            field.ImaginaryComponentValues = Tensor(-1E18f, 2);
            // The orthogonal first and last rows map unit 12 shear to 0.36 * 0.64 + 0.48 * 0.48 in 13.
            double[] rotation = new double[] { 0.36, -0.48, 0.8, 0.8, 0.6, 0, -0.48, 0.64, 0.6 };
            float value = Assert.Single(field.GetTransformedValues(rotation));
            Assert.Equal(expected, value, 5);
            Assert.True(field.TryGetTransformedRange(rotation, out float min, out float max));
            Assert.Equal(value, min);
            Assert.Equal(value, max);
        }
        [Fact]
        public void TransformedRange_KeepsGeneralMatricesAndSkipsMissingSamples()
        {
            ResultFieldExchangeData field = new ResultFieldExchangeData();
            field.Type = ResultFieldTypeEnum.SymmetricTensor;
            field.ComponentIndex = 3;
            field.ComponentValues = new float[6][];
            for (int i = 0; i < 6; i++)
                field.ComponentValues[i] = i < 3 ? new float[] { 10, -5, float.NaN } : new float[3];
            field.ScaleFactor = -2;
            double[] skew = new double[] { 1, 0.25, 0, 0, 1, 0, 0, 0, 1 };
            Assert.Equal(new float[] { -5, 2.5f, float.NaN }, field.GetTransformedValues(skew));
            Assert.True(field.TryGetTransformedRange(skew, out float min, out float max));
            Assert.Equal(-5, min);
            Assert.Equal(2.5f, max);
        }
        [Theory]
        [InlineData(0, -10, 0, 5, 3)]
        [InlineData(0.5f, -7, 4, 3.5f, 2)]
        [InlineData(1, -10, 1, 12, 0)]
        public void RotatedExtremes_SelectTheWinningNodesAfterBlending(float weight, float low, int lowIndex,
                                                                       float high, int highIndex)
        {
            ResultFieldExchangeData Frame(float[] y)
            {
                ResultFieldExchangeData field = new ResultFieldExchangeData();
                field.Type = ResultFieldTypeEnum.Vector;
                field.ComponentIndex = 0;
                field.ComponentValues = new float[][] { new float[y.Length], y, new float[y.Length] };
                return field;
            }
            ResultFieldExchangeData first = Frame(new float[] { 10, -4, -3, -5, 8, float.NaN });
            ResultFieldExchangeData next = Frame(new float[] { -12, 10, -4, 0, 6, -12 });
            double[] rotation = new double[] { 0, -1, 0, 1, 0, 0, 0, 0, 1 };
            Assert.True(first.TryGetTransformedExtremes(rotation, next, weight, out float min, out float max,
                                                        out int minIndex, out int maxIndex));
            Assert.Equal(low, min);
            Assert.Equal(high, max);
            Assert.Equal(lowIndex, minIndex);
            Assert.Equal(highIndex, maxIndex);
        }
        [Fact]
        public void HarmonicPressure_HasNoShearAtAnyAngle()
        {
            FeResults results = CreateResults(77);
            string[] names = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            AddField(results, "STRESS", names, new float[] { 100, 100, 100, 0, 0, 0 });
            AddField(results, "STRESSI", names, new float[] { 50, 50, 50, 0, 0, 0 });
            results.Preprocess();
            //
            string[] components = new string[] { "TRESCA", "PRINCIPAL_MAX", "PRINCIPAL_MIN" };
            HistoryResultField history = GetHarmonicHistory(results, "STRESS", components, 77);
            for (int angle = 0; angle <= 360; angle++)
            {
                double radians = Math.PI * angle / 180;
                double pressure = 100 * Math.Cos(radians) - 50 * Math.Sin(radians);
                Assert.Equal(0, history.Components["TRESCA"].Entries["77"].Values[angle]);
                Assert.InRange(Math.Abs(pressure - history.Components["PRINCIPAL_MAX"].Entries["77"].Values[angle]), 0, 1E-4);
                Assert.InRange(Math.Abs(pressure - history.Components["PRINCIPAL_MIN"].Entries["77"].Values[angle]), 0, 1E-4);
            }
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Max, 0);
            Field maximum = results.GetField(results.GetFieldData("STRESS", "TRESCA", 1, 1));
            Assert.Equal(0, maximum.GetComponentValues("TRESCA")[0]);
        }
        [Fact]
        public void HarmonicTresca_PreservesSmallShearSuperimposedOnPressure()
        {
            FeResults results = CreateResults(77);
            string[] names = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            AddField(results, "STRESS", names, new float[] { 1E8f, 1E8f, 1E8f, 1, 0, 0 });
            AddField(results, "STRESSI", names, new float[] { 0, 0, 0, 0, 0, 0 });
            results.Preprocess();
            //
            FieldData data = results.GetFieldData("STRESS", "TRESCA", 1, 1);
            Assert.Equal(2, results.GetField(data).GetComponentValues("TRESCA")[0]);
            HistoryResultField history = GetHarmonicHistory(results, "STRESS", new string[] { "TRESCA" }, 77);
            HistoryResultEntries curve = history.Components["TRESCA"].Entries["77"];
            for (int angle = 0; angle <= 360; angle++)
                Assert.InRange(Math.Abs(2 * Math.Abs(Math.Cos(angle * Math.PI / 180)) - curve.Values[angle]), 0, 1E-6);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Max, 0);
            Assert.Equal(2, results.GetField(data).GetComponentValues("TRESCA")[0]);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.AngleAtMin, 0);
            Assert.Equal(90, results.GetField(data).GetComponentValues("TRESCA")[0]);
        }
        [Fact]
        public void HarmonicHistory_AfterAnimatingAnotherField_StartsAtZeroDegrees()
        {
            FeResults results = CreateResults(77);
            string[] displacement = new string[] { "U1", "U2", "U3" };
            string[] stress = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            AddField(results, "DISP", displacement, new float[] { 1, 0, 0 });
            AddField(results, "DISPI", displacement, new float[] { 0, 1, 0 });
            AddField(results, "STRESS", stress, new float[] { 12, 0, 0, 0, 0, 0 });
            AddField(results, "STRESSI", stress, new float[] { 5, 0, 0, 0, 0, 0 });
            results.Preprocess();
            // The animation updates only displacement. The last stress field still holds the values at 90 degrees.
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            FieldData animated = results.GetFieldData("DISP", "U1", 1, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 0, animated);
            //
            HistoryResultField history = GetHarmonicHistory(results, "STRESS", new string[] { "S11" }, 77);
            HistoryResultEntries curve = history.Components["S11"].Entries["77"];
            Assert.Equal(12, curve.Values[0], 5);
            Assert.Equal(-5, curve.Values[90], 5);
            Assert.Equal(curve.Values[0], curve.Values[360], 5);
            Assert.Equal(ComplexResultTypeEnum.RealAtAngle, results.ComplexResultType);
            Assert.Equal(0, results.ComplexAngleDeg);
        }
        [Fact]
        public void HarmonicHistory_GathersSelectedNodesAndKeepsTheDisplayedField()
        {
            FeResults results = CreateResults(80, 5, 204);
            string[] names = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", names, new float[] { 3, 0, 0 }, new float[] { 11, 0, 0 }, new float[] { 0, 0, -2 });
            AddField(results, "DISPI", names, new float[] { 4, 0, 0 }, new float[] { 0, 0, 0 }, new float[] { 0, 6, 0 });
            results.Preprocess();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 37);
            FieldData data = results.GetFieldData("DISP", "ALL", 1, 1);
            Field displayed = results.GetField(data);
            //
            HistoryResultField history = GetHarmonicHistory(results, "DISP", new string[] { "U1", "ALL" }, 204, 80, 900);
            HistoryResultEntries x = history.Components["U1"].Entries["80"];
            HistoryResultEntries norm = history.Components["ALL"].Entries["204"];
            Assert.Equal(361, x.Values.Count);
            Assert.Equal(361, norm.Values.Count);
            Assert.Empty(history.Components["ALL"].Entries["900"].Values);
            for (int angle = 0; angle <= 360; angle++)
            {
                double radians = Math.PI * angle / 180;
                double cos = Math.Cos(radians);
                double sin = Math.Sin(radians);
                Assert.Equal(angle, x.Time[angle]);
                Assert.Equal(angle, norm.Time[angle]);
                Assert.InRange(Math.Abs(3 * cos - 4 * sin - x.Values[angle]), 0, 1E-5);
                Assert.InRange(Math.Abs(Math.Sqrt(4 * cos * cos + 36 * sin * sin) - norm.Values[angle]), 0, 1E-5);
            }
            Assert.Equal(ComplexResultTypeEnum.RealAtAngle, results.ComplexResultType);
            Assert.Equal(37, results.ComplexAngleDeg);
            Assert.Same(displayed, results.GetField(data));
        }
        [Theory]
        [InlineData(HistoryResultFilterTypeEnum.Sum, false)]
        [InlineData(HistoryResultFilterTypeEnum.Average, false)]
        [InlineData(HistoryResultFilterTypeEnum.Average, true)]
        public void HarmonicRowFilter_CombinesIndividualCurvesAtEachAngle(HistoryResultFilterTypeEnum type, bool missing)
        {
            FeResults results = CreateResults(80, 5, 204);
            string[] names = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", names, new float[] { 3, 0, 0 }, new float[] { 11, 0, 0 }, new float[] { -3, 0, -2 });
            AddField(results, "DISPI", names, new float[] { 4, 0, 0 }, new float[] { 0, 0, 0 }, new float[] { 0, 6, 0 });
            results.Preprocess();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            string[] components = new string[] { "U1", "ALL" };
            HistoryResultField raw = GetHarmonicHistory(results, "DISP", components, 204, 80);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Filtered", null, RegionTypeEnum.Selection,
                                                                                   "DISP", components);
            output.StepId = 1;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = missing ? new int[] { 204, 80, 900 } : new int[] { 204, 80 };
            output.Filter1.Type = type;
            output.Filter1.Option = HistoryResultFilter.Rows;
            HistoryResultField filtered = results.GetHistorySetFromResultHistoryOutput(output).Fields["DISP"];
            foreach (string name in components)
            {
                HistoryResultComponent original = raw.Components[name];
                HistoryResultEntries curve = filtered.Components[name].Entries[type.ToString()];
                Assert.Equal(361, curve.Values.Count);
                for (int angle = 0; angle <= 360; angle++)
                {
                    double sum = original.Entries["204"].Values[angle] + original.Entries["80"].Values[angle];
                    Assert.Equal(angle, curve.Time[angle]);
                    Assert.Equal(type == HistoryResultFilterTypeEnum.Sum ? sum : sum / 2, curve.Values[angle]);
                }
            }
            output.Filter2.Type = HistoryResultFilterTypeEnum.Maximum;
            output.Filter2.Option = HistoryResultFilter.Row;
            HistoryResultField peak = results.GetHistorySetFromResultHistoryOutput(output).Fields["DISP"];
            HistoryResultEntries x = peak.Components["U1"].Entries[type.ToString()];
            Assert.Equal(new double[] { 270 }, x.Time);
            Assert.Equal(new double[] { type == HistoryResultFilterTypeEnum.Sum ? 4 : 2 }, x.Values);
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(1, 0, 1)]
        [InlineData(0, 1, 1)]
        [InlineData(1, 1, 1)]
        [InlineData(1, 100000000, 2)]
        public void HarmonicFrames_KeepOnlyDistinctNonzeroArraysAndMatchProbes(int r, int im, int arrays)
        {
            const int length = 99;
            double[] origins = new double[length];
            float[] real = new float[length];
            float[] imaginary = new float[length];
            for (int i = 0; i < length; i++)
            {
                origins[i] = i / 3.0 - 10;
                real[i] = (i - 49) * (float)r;
                imaginary[i] = (i - 49) * (float)im;
            }
            float[] angles = new float[] { 0, 45, 90, 270, -90, 127.125f, 360 };
            const float scale = 0.125f;
            AnimationFrameSource source = AnimationFrameSource.CreateHarmonicFromComponents(origins, real, imaginary, angles, scale);
            Assert.Equal((long)length * (sizeof(double) + arrays * sizeof(float)), source.BufferBytes);
            float[] buffer = null;
            for (int frame = 0; frame < angles.Length; frame++)
            {
                buffer = source.GetCoordinates(frame, buffer);
                for (int i = 0; i < length; i++)
                {
                    float projected = Tools.GetComplexRealAtAngle(real[i], imaginary[i], angles[frame]);
                    Assert.Equal((float)(origins[i] + scale * projected), buffer[i]);
                    Assert.Equal(buffer[i], source.GetPoint(i / 3, frame, frame, 0)[i % 3]);
                }
            }
            float[] first = source.GetCoordinates(0, null);
            float[] second = source.GetCoordinates(2, null);
            for (int i = 0; i < length; i++)
                Assert.Equal(0.75f * first[i] + 0.25f * second[i], source.GetPoint(i / 3, 0, 2, 0.25f)[i % 3]);
        }
        [Fact]
        public void Quadrature_PreservesTheSmallerComponentInTheFieldAndHistory()
        {
            FeResults results = CreateResults(77);
            string[] vector = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", vector, new float[] { 1, 1E8f, 4 });
            AddField(results, "DISPI", vector, new float[] { 1E8f, 2, 4 });
            results.Preprocess();
            HistoryResultField history = GetHarmonicHistory(results, "DISP", vector, 77);
            //
            float[][] expected = new float[][]
            {
                new float[] { 1, 1E8f, 4 },
                new float[] { -1E8f, -2, -4 },
                new float[] { -1, -1E8f, -4 },
                new float[] { 1E8f, 2, 4 }
            };
            for (int angle = 0; angle <= 360; angle += 90)
            {
                results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, angle);
                for (int c = 0; c < vector.Length; c++)
                {
                    FieldData data = results.GetFieldData("DISP", vector[c], 1, 1);
                    float value = expected[angle / 90 % 4][c];
                    Assert.Equal(value, results.GetValues(data, new int[] { 77 })[0]);
                    Assert.Equal(value, history.Components[vector[c]].Entries["77"].Values[angle]);
                }
            }
            Assert.Equal(0, history.Components["U3"].Entries["77"].Values[45]);
        }
        [Fact]
        public void Quadrature_RecoversDeviatoricStressUnderLargePressure()
        {
            FeResults results = CreateResults(15);
            string[] stress = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            AddField(results, "STRESS", stress, new float[] { 1E8f, 1E8f, 1E8f, 0, 0, 0 });
            AddField(results, "STRESSI", stress, new float[] { 1, 2, 3, 0, 0, 0 });
            results.Preprocess();
            HistoryResultField history = GetHarmonicHistory(results, "STRESS", new string[] { "MISES", "TRESCA" }, 15);
            Assert.Equal(Math.Sqrt(3), history.Components["MISES"].Entries["15"].Values[90], 6);
            Assert.Equal(2, history.Components["TRESCA"].Entries["15"].Values[90]);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            FieldData data = results.GetFieldData("STRESS", "S11", 1, 1);
            Field field = results.GetField(data);
            Assert.Equal(-1, field.GetComponentValues("PRINCIPAL_MAX")[0]);
            Assert.Equal(-3, field.GetComponentValues("PRINCIPAL_MIN")[0]);
        }
        [Theory]
        [InlineData(1E-25f)]
        [InlineData(1E25f)]
        public void ComplexMagnitude_StaysInRangeForFiniteComponents(float scale)
        {
            Assert.Equal(5, Tools.GetComplexMagnitude(3 * scale, 4 * scale) / scale, 5);
        }
        [Theory]
        [InlineData(1E-25f)]
        [InlineData(1E25f)]
        public void HarmonicInvariants_StayInRangeWhenSquaringWouldLoseTheInput(float scale)
        {
            FeResults results = CreateResults(77);
            string[] vector = new string[] { "U1", "U2", "U3" };
            string[] stress = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            string[] strain = new string[] { "E11", "E22", "E33", "E12", "E23", "E13" };
            AddField(results, "DISP", vector, new float[] { 3 * scale, 4 * scale, 0 });
            AddField(results, "DISPI", vector, new float[3]);
            AddField(results, "STRESS", stress, new float[] { 0, 0, 0, scale, 0, 0 });
            AddField(results, "STRESSI", stress, new float[6]);
            AddField(results, "TOSTRAIN", strain, new float[] { 2 * scale, -scale, -scale, 0, 0, 0 });
            AddField(results, "TOSTRAII", strain, new float[6]);
            results.Preprocess();
            //
            CheckInvariant("DISP", "ALL", 5);
            CheckInvariant("STRESS", "MISES", Math.Sqrt(3));
            CheckInvariant("TOSTRAIN", "EQUIVALENT", 2);
            //
            void CheckInvariant(string field, string component, double expected)
            {
                FieldData data = results.GetFieldData(field, component, 1, 1);
                Assert.InRange(Math.Abs(results.GetField(data).GetComponentValues(component)[0] / scale - expected), 0, 1E-6);
                HistoryResultField history = GetHarmonicHistory(results, field, new string[] { component }, 77);
                HistoryResultEntries curve = history.Components[component].Entries["77"];
                for (int angle = 0; angle <= 360; angle++)
                {
                    double value = expected * Math.Abs(Math.Cos(angle * Math.PI / 180));
                    Assert.InRange(Math.Abs(curve.Values[angle] / scale - value), 0, 1E-6);
                }
            }
        }
        [Fact]
        public void HarmonicInvariants_RepeatExactlyAtTheEndOfTheCycle()
        {
            FeResults results = CreateResults(77);
            string[] vector = new string[] { "U1", "U2", "U3" };
            string[] stress = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            AddField(results, "DISP", vector, new float[] { 0.69f, 0.22f, 0.23f });
            AddField(results, "DISPI", vector, new float[3]);
            AddField(results, "STRESS", stress, new float[] { 0.69f, 0.22f, 0.23f, 0.09f, 0.57f, 0.89f });
            AddField(results, "STRESSI", stress, new float[6]);
            results.Preprocess();
            //
            HistoryResultField displacement = GetHarmonicHistory(results, "DISP", new string[] { "ALL" }, 77);
            HistoryResultField tensor = GetHarmonicHistory(results, "STRESS", new string[] { "MISES" }, 77);
            List<double> norm = displacement.Components["ALL"].Entries["77"].Values;
            List<double> mises = tensor.Components["MISES"].Entries["77"].Values;
            Assert.Equal(norm[0], norm[360]);
            Assert.Equal(mises[0], mises[360]);
        }
        [Fact]
        public void MinimumVectorMagnitude_CanBeExactlyZeroAtQuadrature()
        {
            FeResults results = CreateResults(25);
            string[] vector = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", vector, new float[] { 1E8f, 0, 0 });
            AddField(results, "DISPI", vector, new float[] { 0, 0, 0 });
            results.Preprocess();
            FieldData data = results.GetFieldData("DISP", "ALL", 1, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Min, 0);
            Assert.Equal(0, results.GetField(data).GetComponentValues("ALL")[0]);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.AngleAtMin, 0);
            Assert.Equal(90, results.GetField(data).GetComponentValues("ALL")[0]);
        }
        private static FeResults CreateResults(params int[] nodeIds)
        {
            FeResults results = new FeResults("Harmonic.frd", null);
            Dictionary<int, int> lookup = new Dictionary<int, int>();
            for (int i = 0; i < nodeIds.Length; i++) lookup.Add(nodeIds[i], i);
            results.SetMesh(new FeMesh(MeshRepresentation.Results), lookup);
            return results;
        }
        private static void AddField(FeResults results, string name, string[] components, params float[][] rows)
        {
            Field field = new Field(name);
            for (int i = 0; i < components.Length; i++)
            {
                float[] values = new float[rows.Length];
                for (int j = 0; j < rows.Length; j++) values[j] = rows[j][i];
                field.AddComponent(components[i], values);
            }
            FieldData data = new FieldData(name, null, 1, 1);
            data.StepType = StepTypeEnum.SteadyStateDynamics;
            data.Time = 5;
            results.AddField(data, field);
        }
        private static HistoryResultField GetHarmonicHistory(FeResults results, string field, string[] components, params int[] ids)
        {
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("History", null, RegionTypeEnum.Selection,
                                                                                   field, components);
            output.StepId = 1;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = ids;
            return results.GetHistorySetFromResultHistoryOutput(output).Fields[field];
        }
    }
}
