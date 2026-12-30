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
using System.IO;
using System.IO.Compression;
using CaeGlobals;
using CaeMesh;
using CaeResults;
using Xunit;

namespace PrePoMax.Tests
{
    public class ComplexResultStateTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Fact]
        public void HarmonicFrames_RetainTheOffsetAndComponentsAfterAViewChange()
        {
            FeResults results = CreateResults();
            BasePart part = Assert.Single(results.Mesh.Parts).Value;
            part.Offset = new double[] { 7.25, -3.625, 0.125 };
            float[] angles = new float[] { 90, 0, 180, 270, 360 };
            FieldData data = results.GetFieldData("DISP", "U1", 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, angles[0], data);
            results.SetMeshDeformation(0.5f, 2, 1);
            PartExchangeData geometry = results.GetVisualizationNodesCellsAndValues(part, data);
            AnimationFrameSource source = results.GetHarmonicFrameSource(part, geometry.Nodes, data, 0.5f, angles);
            Assert.NotNull(source);
            Assert.NotNull(source.ResultFieldProvider);
            geometry.NodesAnimation = new NodesExchangeData[angles.Length];
            geometry.ExtremeNodesAnimation = new NodesExchangeData[angles.Length];
            Assert.True(results.TryFillHarmonicFrames(part, data, geometry, angles, 0.5f));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            int i = Array.IndexOf(geometry.Nodes.Ids, 9);
            Assert.True(i >= 0);
            float[] values = new float[] { -4, 3, -3, 4, 3 };
            for (int frame = 0; frame < angles.Length; frame++)
            {
                double x = -1.5 + 7.25 + 0.5 * values[frame];
                Assert.Equal(new double[] { x, -2.625, 1.125 }, source.GetPoint(i, frame, frame, 0));
                Assert.Equal(x, source.GetCoordinates(frame, null)[3 * i]);
                Assert.Equal(values[frame], source.ResultFieldProvider(frame).ComponentValues[0][i]);
                if (frame > 0 && frame < angles.Length - 1)
                {
                    Assert.Equal(values[frame], geometry.NodesAnimation[frame].Values[i]);
                    Assert.Equal(new float[] { values[frame], values[frame] }, geometry.ExtremeNodesAnimation[frame].Values);
                }
            }
        }
        [Theory]
        [InlineData(false, ComplexResultTypeEnum.Max, "ALL", 5)]
        [InlineData(true, ComplexResultTypeEnum.RealAtAngle, "U2", 4)]
        [InlineData(true, ComplexResultTypeEnum.Max, "ALL", 5)]
        public void ExtremeNodes_ReadTheCurrentViewBeforeAnyNodalQuery(bool rotated, ComplexResultTypeEnum mode,
                                                                       string component, double expected)
        {
            FeResults results = CreateResults();
            BasePart part = Assert.Single(results.Mesh.Parts).Value;
            if (rotated) AddTurnedField(results, "DISP");
            FieldData data = results.GetFieldData(rotated ? "Turned" : "DISP", component, 2, 1);
            results.GetField(data);
            results.SetComplexResultTypeAndAngle(mode, 90);
            NodesExchangeData nodes = results.GetScaledExtremeValues(part.Name, data, 1);
            Assert.Equal(expected, nodes.Values[0], 3);
            Assert.Equal(expected, nodes.Values[1], 3);
        }
        [Fact]
        public void RotationDefinedInPhase_CanReturnTheNormOnTheFirstRealRead()
        {
            FeResults results = CreateForceResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            AddTurnedField(results, "FORC");
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Real, 0);
            FieldData norm = results.GetFieldData("Turned", "ALL", 2, 1, true);
            Assert.True(norm.Valid);
            Assert.Equal(3, Value(results, norm));
        }
        [Fact]
        public void RotatedComponentQueries_FollowTheDisplayedRepresentationWithoutReadingTheField()
        {
            FeResults results = CreateForceResults();
            AddTurnedField(results, "FORC");
            FieldData norm = results.GetFieldData("Turned", "ALL", 2, 1);
            Assert.Equal(4, results.GetFieldComponentNames("Turned").Length);
            Assert.Equal(3, Value(results, norm));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            Assert.False(results.FieldExists("Turned", "ALL", 2, 1));
            Assert.False(results.GetFieldData("Turned", "ALL", 2, 1, true).Valid);
            Assert.False(results.IsComponentInvariant(norm));
            Assert.Equal(new string[] { "F1", "F2", "F3" }, results.GetFieldComponentNames("Turned"));
            Assert.DoesNotContain("ALL", results.GetAllVisibleFiledNameComponentNames()["Turned"]);
            Assert.Equal(233.130102, Value(results, results.GetFieldData("Turned", "F2", 2, 1)), 4);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Max, 0);
            Assert.False(results.FieldExists("Turned", "F2", 2, 1));
            Assert.True(results.FieldExists("Turned", "ALL", 2, 1));
            Assert.True(results.GetFieldData("Turned", "ALL", 2, 1, true).Valid);
            Assert.True(results.IsComponentInvariant(norm));
            Assert.Equal(new string[] { "ALL" }, results.GetFieldComponentNames("Turned"));
            Assert.Equal(5, Value(results, norm), 3);
        }
        [Fact]
        public void SameAngle_UpdatesASecondFieldAndIncrement()
        {
            FeResults results = CreateResults();
            FieldData displacement = results.GetFieldData("DISP", "U1", 2, 1);
            FieldData stress = results.GetFieldData("STRESS", "S11", 2, 1);
            FieldData second = results.GetFieldData("STRESS", "S11", 2, 2);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90, displacement);
            Assert.Equal(-4, Value(results, displacement), 5);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90, stress);
            Assert.Equal(-5, Value(results, stress), 5);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90, second);
            Assert.Equal(-10, Value(results, second), 5);
        }
        [Fact]
        public void SameAngle_AfterAnimation_UpdatesAllFields()
        {
            FeResults results = CreateResults();
            FieldData displacement = results.GetFieldData("DISP", "U1", 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90, displacement);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal(-5, Value(results, results.GetFieldData("STRESS", "S11", 2, 1)), 5);
            Assert.Equal(-8, Value(results, results.GetFieldData("DISP", "U1", 2, 2)), 5);
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Imaginary, 4)]
        [InlineData(ComplexResultTypeEnum.Magnitude, 5)]
        [InlineData(ComplexResultTypeEnum.RealAtAngle, -4)]
        public void ReadResultBlock_ReappliesTheSavedRepresentation(ComplexResultTypeEnum mode, double expected)
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(mode, 90);
            FeResults restored = RoundTrip(results);
            Assert.Equal(mode, restored.ComplexResultType);
            Assert.Equal(expected, Value(restored, restored.GetFieldData("DISP", "U1", 2, 1)), 5);
            restored.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Real, 0);
            Assert.Equal(3, Value(restored, restored.GetFieldData("DISP", "U1", 2, 1)));
        }
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Export_AfterRestoringOnlyTheAnimatedField_WritesRealAndImaginaryParts(bool frd)
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Real, 0, results.GetFieldData("DISP", "U1", 2, 1));
            FeResults restored;
            if (frd)
            {
                using TemporaryFolder folder = new TemporaryFolder();
                string path = folder.GetFileName("Export.frd");
                FrdFileWriter.Write(path, results);
                restored = FrdFileReader.Read(path);
            }
            else restored = RoundTrip(results);
            //
            FieldData stress = restored.GetFieldData("STRESS", "S11", 2, 2);
            Assert.Equal(24, Value(restored, stress));
            restored.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            Assert.Equal(10, Value(restored, stress));
        }
        [Theory]
        [InlineData(2, 3)]
        [InlineData(3, 5)]
        public void FrdRoundTrip_SeparatesHarmonicSweepsAtTheSameFrequencies(int firstStep, int secondStep)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] vector = new string[] { "U1", "U2", "U3" };
            int[] steps = new int[] { firstStep, secondStep };
            foreach (int step in steps)
            {
                for (int increment = 1; increment <= 2; increment++)
                {
                    AddField(results, "DISP", vector, increment, step, StepTypeEnum.SteadyStateDynamics, step);
                    AddField(results, "DISPI", vector, increment, -step, StepTypeEnum.SteadyStateDynamics, step);
                }
            }
            results.PrepareComplexResults();
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Sweeps.frd");
            FrdFileWriter.Write(path, results);
            FeResults restored = FrdFileReader.Read(path);
            Assert.Equal(new int[] { 1, firstStep, secondStep }, restored.GetAllStepIds());
            foreach (int step in steps)
            {
                Assert.Equal(new int[] { 1, 2 }, restored.GetStepIncrementIds(step));
                for (int increment = 1; increment <= 2; increment++)
                {
                    FieldData data = restored.GetFieldData("DISP", "U1", step, increment);
                    Assert.Equal(10 * increment, data.Time);
                    restored.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Real, 0);
                    Assert.Equal(step * increment, Value(restored, data));
                    restored.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
                    Assert.Equal(-step * increment, Value(restored, data));
                }
            }
        }
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void HistoryRows_KeepBothSweepsAtRepeatedFrequencies(bool forCsv, bool sparse)
        {
            FeResults results = CreateSweeps();
            HistoryResultData data = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultComponent component = results.GetHistoryResultComponent("Response", "DISP", "U1");
            HistoryResultEntries second = new HistoryResultEntries("6", false);
            second.Add(120, 10);
            if (!sparse) second.Add(140, 20);
            second.Add(120, 30);
            second.Add(140, 40);
            component.Entries.Add(second.Name, second);
            results.GetHistoryOutputData(data, out string[] names, out object[][] rows, forCsv);
            Assert.Equal(3, names.Length);
            Assert.Equal(4, rows.Length);
            Assert.Equal(new object[] { 120.0, 1.0, 10.0 }, rows[0]);
            Assert.Equal(new object[] { 140.0, 2.0, sparse ? null : (object)20.0 }, rows[1]);
            Assert.Equal(new object[] { 120.0, 3.0, 30.0 }, rows[2]);
            Assert.Equal(new object[] { 140.0, 4.0, 40.0 }, rows[3]);
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void DerivedHistory_PairsTheSameSweepAtRepeatedFrequencies(bool xy)
        {
            FeResults results = CreateSweeps();
            HistoryResultData a = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultData b = new HistoryResultData("Response", "DISP", "U2");
            if (xy) results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", a, b));
            else results.AddResultHistoryOutput(new ResultHistoryOutputFromMergedHistories("Both", a, b, null, null));
            HistoryResultData data = new HistoryResultData("Both", xy ? "XY" : "MERGED", "VALUE");
            results.GetHistoryOutputData(data, out _, out object[][] rows, false);
            Assert.Equal(4, rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                if (!xy) Assert.Equal(120.0 + 20 * (i % 2), rows[i][0]);
                Assert.Equal(i + 1.0, rows[i][xy ? 0 : 1]);
                Assert.Equal(-10.0 * (i + 1), rows[i][xy ? 1 : 2]);
            }
        }
        [Theory]
        [InlineData(HistoryResultFilterTypeEnum.Minimum, 1, -3)]
        [InlineData(HistoryResultFilterTypeEnum.Maximum, 3, 5)]
        public void ExtremeRowFilter_ChoosesOneSampleWhenFrequenciesRepeat(HistoryResultFilterTypeEnum type, int a, int b)
        {
            FeResults results = CreateSweeps();
            HistoryResultComponent component = results.GetHistoryResultComponent("Response", "DISP", "U1");
            HistoryResultEntries second = new HistoryResultEntries("6", false);
            second.Add(120, -3);
            second.Add(140, 0);
            second.Add(120, 5);
            second.Add(140, 1);
            component.Entries.Add(second.Name, second);
            component.ApplyFilter(new HistoryResultFilter { Type = type, Option = HistoryResultFilter.Row });
            Assert.Equal(new double[] { 120 }, component.Entries["9"].Time);
            Assert.Equal(new double[] { a }, component.Entries["9"].Values);
            Assert.Equal(new double[] { 120 }, second.Time);
            Assert.Equal(new double[] { b }, second.Values);
            Assert.Equal(new int[] { 1 }, second.Count);
        }
        [Theory]
        [InlineData(true, false)]
        [InlineData(false, false)]
        [InlineData(true, true)]
        [InlineData(false, true)]
        public void PeakHistory_KeepsTheWinningSweepWhenCombinedWithAnotherSeries(bool reverse, bool save)
        {
            FeResults results = CreateSweeps();
            HistoryResultData full = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultData source = new HistoryResultData("Response", "DISP", "U2");
            var peak = new ResultHistoryOutputFromExtractedEntry("Peak", source, "9");
            peak.Filter1 = new HistoryResultFilter { Type = HistoryResultFilterTypeEnum.Minimum, Option = HistoryResultFilter.Row };
            results.AddResultHistoryOutput(peak);
            if (save) results = RoundTrip(results, true);
            HistoryResultData filtered = new HistoryResultData("Peak", "EXTRACTED", "VALUE");
            HistoryResultData x = reverse ? filtered : full;
            HistoryResultData y = reverse ? full : filtered;
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", x, y));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Single(rows);
            Assert.Equal(reverse ? new object[] { -40.0, 4.0 } : new object[] { 4.0, -40.0 }, rows[0]);
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ExtractedAndMergedSweeps_KeepTheRemainingPositionsWhenValuesAreNotFinite(bool merge)
        {
            FeResults results = CreateSweeps();
            HistoryResultData full = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultData source = new HistoryResultData("Response", "DISP", "U2");
            HistoryResultEntries y = results.GetHistoryResultComponent("Response", "DISP", "U2").Entries["9"];
            y.Values[0] = double.NaN;
            y.Values[1] = double.PositiveInfinity;
            if (merge)
                results.AddResultHistoryOutput(new ResultHistoryOutputFromMergedHistories("Finite", full, source, null, null));
            else results.AddResultHistoryOutput(new ResultHistoryOutputFromExtractedEntry("Finite", source, "9"));
            HistoryResultData finite = new HistoryResultData("Finite", merge ? "MERGED" : "EXTRACTED", "VALUE");
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", full, finite));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Equal(2, rows.Length);
            Assert.Equal(3.0, rows[0][0]);
            Assert.Equal(4.0, rows[1][0]);
            Assert.Equal(-30.0, rows[0][merge ? 2 : 1]);
            Assert.Equal(-40.0, rows[1][merge ? 2 : 1]);
        }
        [Theory]
        [InlineData(true, true)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(false, false)]
        public void PairedSweeps_MatchFieldPrecisionOnlyAtCorrespondingRows(bool reverse, bool peakOnly)
        {
            FeResults results = CreateSweeps();
            HistoryResultData a = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultEntries x = results.GetHistoryResultComponent("Response", "DISP", "U1").Entries["9"];
            x.Time[1] = x.Time[3] = 200.8322450652;
            for (int i = 0; i < 4; i++)
            {
                Field field = new Field("FORC");
                float[] values = new float[results.Mesh.Nodes.Count];
                Array.Fill(values, -10 * (i + 1));
                field.AddComponent("F1", values);
                FieldData data = new FieldData("FORC", null, 2, i + 1);
                data.StepType = StepTypeEnum.SteadyStateDynamics;
                data.Time = (float)x.Time[i];
                results.AddField(data, field);
            }
            var output = new ResultHistoryOutputFromField("Field", null, RegionTypeEnum.Selection, "FORC", new string[] { "F1" });
            output.CreationIds = new int[] { 9 };
            output.StepId = 2;
            results.AddResultHistoryOutput(output);
            HistoryResultData b = new HistoryResultData("Field", "FORC", "F1");
            if (peakOnly)
            {
                var peak = new ResultHistoryOutputFromExtractedEntry("Peak", b, "9");
                peak.Filter1 = new HistoryResultFilter();
                peak.Filter1.Type = HistoryResultFilterTypeEnum.Minimum;
                peak.Filter1.Option = HistoryResultFilter.Row;
                results.AddResultHistoryOutput(peak);
                b = new HistoryResultData("Peak", "EXTRACTED", "VALUE");
            }
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", reverse ? b : a, reverse ? a : b));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Equal(peakOnly ? 1 : 4, rows.Length);
            Assert.Equal(reverse ? new object[] { -40.0, 4.0 } : new object[] { 4.0, -40.0 }, rows[rows.Length - 1]);
        }
        [Theory]
        [InlineData(200.8322450652, 200.8322450653)]
        [InlineData(120.0, 120.00000004)]
        public void PairedSweeps_DoNotCollapseDistinctDoublePrecisionFrequencies(double first, double second)
        {
            FeResults results = CreateSweeps();
            HistoryResultData a = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultData b = new HistoryResultData("Response", "DISP", "U2");
            HistoryResultEntries x = results.GetHistoryResultComponent("Response", "DISP", "U1").Entries["9"];
            HistoryResultEntries y = results.GetHistoryResultComponent("Response", "DISP", "U2").Entries["9"];
            x.Time[1] = x.Time[3] = first;
            y.Time[1] = y.Time[3] = second;
            Assert.Equal((float)x.Time[1], (float)y.Time[1]);
            Assert.Throws<CaeException>(() => results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", a, b)));
            Assert.False(results.ContainsResultHistoryOutput("Both"));
        }
        [Fact]
        public void XYHistory_RejectsAmbiguousPairsAndInterpolatesSingleValuedSources()
        {
            FeResults results = CreateSweeps();
            HistoryResultEntries x = results.GetHistoryResultComponent("Response", "DISP", "U1").Entries["9"];
            x.Time.RemoveRange(2, 2);
            x.Values.RemoveRange(2, 2);
            HistoryResultData a = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultData b = new HistoryResultData("Response", "DISP", "U2");
            ResultHistoryOutputXY xy = new ResultHistoryOutputXY("Both", a, b);
            Assert.Throws<CaeException>(() => results.AddResultHistoryOutput(xy));
            Assert.False(results.ContainsResultHistoryOutput("Both"));
            //
            HistoryResultEntries y = results.GetHistoryResultComponent("Response", "DISP", "U2").Entries["9"];
            y.Time[0] = 110;
            y.Time[1] = 130;
            y.Time[2] = 150;
            y.Time[3] = 170;
            results.AddResultHistoryOutput(xy);
            Assert.Equal(new double[] { -15, -25 }, results.GetHistoryResultComponent("Both", "XY", "VALUE").Entries["9"].Values);
        }
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void SparseSweeps_PreserveSolverRowsOnExportAndExtraction(bool reopen, bool compressed)
        {
            FeResults results = CreateSparseSweeps();
            if (reopen) results = RoundTrip(results, compressed);
            HistoryResultData real = new HistoryResultData("TOP", "DISPLACEMENTS_RE", "U1");
            HistoryResultData imag = new HistoryResultData("TOP", "DISPLACEMENTS_IM", "U1");
            HistoryResultData mag = new HistoryResultData("TOP", "DISPLACEMENTS_MAG", "U1");
            results.GetHistoryOutputData(imag, out _, out object[][] rows, true);
            Assert.Equal(2, rows.Length);
            Assert.Equal(new object[] { 100.0, 12.0, null }, rows[0]);
            Assert.Equal(new object[] { 100.0, null, 24.0 }, rows[1]);
            results.GetHistoryOutputData(mag, out _, out rows, false);
            Assert.Equal(2, rows.Length);
            Assert.Equal(new object[] { 100.0, null, 13.0 }, rows[0]);
            Assert.Equal(new object[] { 100.0, 25.0, null }, rows[1]);
            //
            results.AddResultHistoryOutput(new ResultHistoryOutputFromExtractedEntry("Full", real, "6"));
            results.AddResultHistoryOutput(new ResultHistoryOutputFromExtractedEntry("Sparse", imag, "6"));
            if (compressed) results = RoundTrip(results, true);
            HistoryResultData x = new HistoryResultData("Full", "EXTRACTED", "VALUE");
            HistoryResultData y = new HistoryResultData("Sparse", "EXTRACTED", "VALUE");
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", x, y));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out rows, false);
            Assert.Equal(new object[] { -7.0, 24.0 }, Assert.Single(rows));
            results.AddResultHistoryOutput(new ResultHistoryOutputFromMergedHistories("Reverse", y, x, null, null));
            results.GetHistoryOutputData(new HistoryResultData("Reverse", "MERGED", "VALUE"), out _, out rows, false);
            Assert.Equal(new object[] { 100.0, 24.0, -7.0 }, Assert.Single(rows));
        }
        [Fact]
        public void SparseSweeps_RefuseEquationsAcrossDifferentStepsAtTheSameFrequency()
        {
            FeResults results = CreateSparseSweeps();
            var equation = new ResultHistoryOutputFromEquation("Doubled", "=2 * TOP.DISPLACEMENTS_IM.U1");
            Assert.Throws<CaeException>(() => results.AddResultHistoryOutput(equation));
            Assert.False(results.ContainsResultHistoryOutput("Doubled"));
        }
        [Theory]
        [InlineData(HistoryResultFilterTypeEnum.Sum)]
        [InlineData(HistoryResultFilterTypeEnum.Average)]
        public void SparseSweeps_DoNotCombineDifferentSolverRows(HistoryResultFilterTypeEnum type)
        {
            FeResults results = CreateSparseSweeps();
            HistoryResultComponent imag = results.GetHistoryResultComponent("TOP", "DISPLACEMENTS_IM", "U1");
            HistoryResultFilter filter = new HistoryResultFilter { Type = type, Option = HistoryResultFilter.Rows };
            Assert.Throws<CaeException>(() => imag.ApplyFilter(filter));
            Assert.Equal(12, Assert.Single(imag.Entries["7"].Values));
            Assert.Equal(24, Assert.Single(imag.Entries["6"].Values));
        }
        [Fact]
        public void SparseSweeps_ExtremeRowExcludesTheOtherSweepAtTheSameFrequency()
        {
            FeResults results = CreateSparseSweeps();
            HistoryResultComponent imag = results.GetHistoryResultComponent("TOP", "DISPLACEMENTS_IM", "U1");
            HistoryResultFilter filter = new HistoryResultFilter { Type = HistoryResultFilterTypeEnum.Maximum };
            filter.Option = HistoryResultFilter.Row;
            imag.ApplyFilter(filter);
            Assert.Empty(imag.Entries["7"].Values);
            Assert.Equal(24, Assert.Single(imag.Entries["6"].Values));
            HistoryResultComponent saved = RoundTrip(results).GetHistoryResultComponent("TOP", "DISPLACEMENTS_IM", "U1");
            Assert.Empty(saved.Entries["7"].Time);
            Assert.Equal(100, Assert.Single(saved.Entries["6"].Time));
        }
        [Fact]
        public void SparseSweeps_StillInterpolateAnIndependentTable()
        {
            FeResults results = CreateSparseSweeps();
            HistoryResultData imag = new HistoryResultData("TOP", "DISPLACEMENTS_IM", "U1");
            results.AddResultHistoryOutput(new ResultHistoryOutputFromExtractedEntry("Sparse", imag, "6"));
            HistoryResultEntries reference = new HistoryResultEntries("6", false);
            reference.Add(90, 2);
            reference.Add(110, 4);
            HistoryResultComponent table = new HistoryResultComponent("TABLE");
            table.Entries.Add(reference.Name, reference);
            results.GetHistoryResultField("TOP", "DISPLACEMENTS_IM").Components.Add(table.Name, table);
            HistoryResultData x = new HistoryResultData("Sparse", "EXTRACTED", "VALUE");
            HistoryResultData y = new HistoryResultData("TOP", "DISPLACEMENTS_IM", "TABLE");
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", x, y));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Equal(new object[] { 24.0, 3.0 }, Assert.Single(rows));
        }
        [Theory]
        [InlineData(2, false, false)]
        [InlineData(3, false, false)]
        [InlineData(3, true, false)]
        [InlineData(3, false, true)]
        [InlineData(3, true, true)]
        public void SelectedSweep_MatchesOnlyItsOwnRowsInARepeatedFrequencyHistory(int step, bool reverse, bool oneIncrement)
        {
            FeResults results = CreateRepeatedFieldSweeps();
            HistoryResultData a = new HistoryResultData("Response", "DISP", "U1");
            HistoryResultEntries x = results.GetHistoryResultComponent("Response", "DISP", "U1").Entries["9"];
            x.Time[0] = x.Time[2] = 10;
            x.Time[1] = x.Time[3] = 20;
            var output = new ResultHistoryOutputFromField("Field", null, RegionTypeEnum.Selection, "DISP", new string[] { "U1" });
            output.CreationIds = new int[] { 9 };
            output.StepId = step;
            output.ComplexResultType = ComplexResultTypeEnum.Imaginary;
            if (oneIncrement) output.StepIncrementId = 2;
            results.AddResultHistoryOutput(output);
            HistoryResultData b = new HistoryResultData("Field", "DISP", "U1");
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", reverse ? b : a, reverse ? a : b));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Equal(oneIncrement ? 1 : 2, rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                int increment = oneIncrement ? 2 : i + 1;
                Assert.Equal((double)((step - 2) * 2 + increment), rows[i][reverse ? 1 : 0]);
                Assert.Equal((double)(-step * increment), rows[i][reverse ? 0 : 1]);
            }
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ExplicitlySelectedSweeps_CanStillBeComparedByFrequency(bool equation)
        {
            FeResults results = CreateRepeatedFieldSweeps();
            foreach (int step in new int[] { 2, 3 })
            {
                var output = new ResultHistoryOutputFromField("Step" + step, null, RegionTypeEnum.Selection, "DISP",
                                                              new string[] { "U1" });
                output.CreationIds = new int[] { 9 };
                output.StepId = step;
                output.ComplexResultType = ComplexResultTypeEnum.Imaginary;
                results.AddResultHistoryOutput(output);
            }
            if (equation)
            {
                results.AddResultHistoryOutput(new ResultHistoryOutputFromEquation("Diff", "=Step2.DISP.U1 - Step3.DISP.U1"));
                HistoryResultComponent diff = results.GetHistoryResultComponent("Diff", "EQUATION", "VALUE");
                Assert.Equal(new double[] { 1, 2 }, diff.Entries["9"].Values);
            }
            else
            {
                HistoryResultData a = new HistoryResultData("Step2", "DISP", "U1");
                HistoryResultData b = new HistoryResultData("Step3", "DISP", "U1");
                results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", a, b));
                results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
                Assert.Equal(2, rows.Length);
                Assert.Equal(new object[] { -2.0, -3.0 }, rows[0]);
                Assert.Equal(new object[] { -4.0, -6.0 }, rows[1]);
            }
        }
        [Theory]
        [InlineData(2, false, false)]
        [InlineData(3, false, true)]
        [InlineData(2, true, true)]
        [InlineData(3, true, false)]
        public void MixedHistory_MatchesSelectedSweepAfterStaticRows(int step, bool reverse, bool save)
        {
            FeResults results = CreateRepeatedFieldSweeps();
            string[] components = new string[] { "U1" };
            var real = new ResultHistoryOutputFromField("AllReal", null, RegionTypeEnum.Selection, "DISP", components);
            real.CreationIds = new int[] { 9 };
            results.AddResultHistoryOutput(real);
            var imaginary = new ResultHistoryOutputFromField("Pick", null, RegionTypeEnum.Selection, "DISP", components);
            imaginary.CreationIds = new int[] { 9 };
            imaginary.StepId = step;
            imaginary.ComplexResultType = ComplexResultTypeEnum.Imaginary;
            results.AddResultHistoryOutput(imaginary);
            if (save) results = RoundTrip(results, true);
            HistoryResultData a = new HistoryResultData("AllReal", "DISP", "U1");
            HistoryResultData b = new HistoryResultData("Pick", "DISP", "U1");
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", reverse ? b : a, reverse ? a : b));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Equal(2, rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                double value = step * (i + 1);
                Assert.Equal(value, rows[i][reverse ? 1 : 0]);
                Assert.Equal(-value, rows[i][reverse ? 0 : 1]);
            }
        }
        [Theory]
        [InlineData(true, false, 3)]
        [InlineData(true, true, 3)]
        [InlineData(true, false, 4)]
        [InlineData(true, true, 4)]
        [InlineData(false, false, 2)]
        [InlineData(false, true, 3)]
        public void MixedHistory_DistinguishesModalAndForcedRowsAtTheSameFrequency(bool twoSweeps, bool reverse, int selected)
        {
            FeResults results = CreateSweeps();
            string[] vector = new string[] { "U1", "U2", "U3" };
            for (int step = 2; step <= (twoSweeps ? 4 : 3); step++)
            {
                for (int i = 1; i <= 2; i++)
                {
                    if (step == 3) AddField(results, "DISP", vector, i, 300, StepTypeEnum.Frequency, step);
                    else
                    {
                        AddField(results, "DISP", vector, i, step, StepTypeEnum.SteadyStateDynamics, step);
                        AddField(results, "DISPI", vector, i, -step, StepTypeEnum.SteadyStateDynamics, step);
                    }
                }
            }
            results.PrepareComplexResults();
            foreach (int step in new int[] { -1, selected })
            {
                string name = step == -1 ? "AllReal" : "Pick";
                var output = new ResultHistoryOutputFromField(name, null, RegionTypeEnum.Selection, "DISP", new string[] { "U1" });
                output.CreationIds = new int[] { 9 };
                output.StepId = step;
                if (step > 0 && step != 3) output.ComplexResultType = ComplexResultTypeEnum.Imaginary;
                results.AddResultHistoryOutput(output);
            }
            results = RoundTrip(results, reverse);
            HistoryResultData a = new HistoryResultData("AllReal", "DISP", "U1");
            HistoryResultData b = new HistoryResultData("Pick", "DISP", "U1");
            results.AddResultHistoryOutput(new ResultHistoryOutputXY("Both", reverse ? b : a, reverse ? a : b));
            results.GetHistoryOutputData(new HistoryResultData("Both", "XY", "VALUE"), out _, out object[][] rows, false);
            Assert.Equal(2, rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                double value = (selected == 3 ? 300 : selected) * (i + 1);
                Assert.Equal(value, rows[i][reverse ? 1 : 0]);
                Assert.Equal(selected == 3 ? value : -value, rows[i][reverse ? 0 : 1]);
            }
        }
        private static FeResults CreateRepeatedFieldSweeps()
        {
            FeResults results = CreateSweeps();
            string[] vector = new string[] { "U1", "U2", "U3" };
            for (int current = 2; current <= 3; current++)
            {
                for (int increment = 1; increment <= 2; increment++)
                {
                    AddField(results, "DISP", vector, increment, current, StepTypeEnum.SteadyStateDynamics, current);
                    AddField(results, "DISPI", vector, increment, -current, StepTypeEnum.SteadyStateDynamics, current);
                }
            }
            results.PrepareComplexResults();
            return results;
        }
        private static FeResults CreateSparseSweeps()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Sweeps.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string nodal = " displacements (vx,vy,vz) for set TOP and time  0.1000000E+03";
            File.WriteAllLines(path, new string[]
            {
                " S T E P       2", "",
                header + "0.1000000000000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                nodal, "", "    6   3  0  0", "    7   5  0  0", "", nodal, "", "    7  12  0  0", "",
                " S T E P       3", "",
                nodal, "", "    6  -7  0  0", "    7   8  0  0", "", nodal, "", "    6  24  0  0", ""
            });
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            results.SetHistory(DatFileReader.Read(path, Array.Empty<string>(), false, false, null, out _, out _));
            return results;
        }
        private static FeResults CreateSweeps()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            HistoryResults history = new HistoryResults("Results");
            HistoryResultSet set = new HistoryResultSet("Response");
            HistoryResultField field = new HistoryResultField("DISP");
            foreach (string name in new string[] { "U1", "U2" })
            {
                HistoryResultComponent component = new HistoryResultComponent(name);
                HistoryResultEntries entry = new HistoryResultEntries("9", false);
                for (int i = 0; i < 4; i++) entry.Add(120 + 20 * (i % 2), (name == "U1" ? 1 : -10) * (i + 1));
                component.Entries.Add(entry.Name, entry);
                field.Components.Add(name, component);
            }
            set.Fields.Add(field.Name, field);
            history.Sets.Add(set.Name, set);
            results.SetHistory(history);
            return results;
        }
        [Theory]
        [InlineData(StepTypeEnum.ComplexFrequency, "PDISP", "MAG2", "PHA2")]
        [InlineData(StepTypeEnum.Frequency, "PSTRESS", "MAGXY", "PHAXY")]
        [InlineData(StepTypeEnum.SteadyStateDynamics, "PDISP", "MAG2", "PHA2")]
        public void AxisymmetricPolarFields_ScaleOnlyModeMagnitudes(StepTypeEnum type, string fieldName,
                                                                    string magnitude, string phase)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            results.ModelSpace = "Axisymmetric";
            FieldData data = new FieldData(fieldName, magnitude, 2, 1);
            data.StepType = type;
            data.GlobalIncrementId = 3;
            data.Time = 100;
            Field field = new Field(fieldName);
            field.AddComponent(magnitude, new float[] { 0, 0, 12, 0, 0, 0, 0, 3127.86f });
            field.AddComponent(phase, new float[] { 0, 0, -90, 0, 0, 0, 0, 180 });
            results.AddField(data, field);
            //
            FrdFileReader.ScaleAxisymmetricModesToRevolution(results);
            double expected = type == StepTypeEnum.SteadyStateDynamics ? 3127.86 : 3127.86 / Math.Sqrt(180);
            Assert.Equal(expected, field.GetComponentMax(magnitude), 3);
            Assert.Equal(-90, field.GetComponentMin(phase));
            Assert.Equal(180, field.GetComponentMax(phase));
            //
            FeResults saved = RoundTrip(results);
            Assert.Equal(field.GetComponentMax(magnitude), saved.GetField(data).GetComponentMax(magnitude));
            Assert.Equal(expected, saved.GetField(data).GetComponentMax(magnitude), 3);
            Assert.Equal(-90, saved.GetField(data).GetComponentMin(phase));
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Polar.frd");
            FrdFileWriter.Write(path, saved);
            FeResults exported = FrdFileReader.Read(path);
            Assert.Equal(3127.86f, exported.GetField(data).GetComponentMax(magnitude));
            Assert.Equal(-90, exported.GetField(data).GetComponentMin(phase));
            Assert.Equal(180, exported.GetField(data).GetComponentMax(phase));
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real, -3)]
        [InlineData(ComplexResultTypeEnum.Imaginary, -4)]
        [InlineData(ComplexResultTypeEnum.RealAtAngle, 4)]
        [InlineData(ComplexResultTypeEnum.Magnitude, 5)]
        [InlineData(ComplexResultTypeEnum.Phase, 233.130102)]
        public void RotatedDisplacement_UsesTheComplexVectorInLocalAxes(ComplexResultTypeEnum mode, double expected)
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "DISP");
            FieldData local = results.GetFieldData("Turned", "U2", 2, 1);
            Assert.Equal(-3, Value(results, local));
            results.SetComplexResultTypeAndAngle(mode, 90, local);
            double actual = Value(results, local);
            if (mode == ComplexResultTypeEnum.Phase) actual = (actual + 360) % 360;
            Assert.Equal(expected, actual, 4);
        }
        [Fact]
        public void RotatedField_IsACompleteVectorBeforeTheFirstRead()
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "DISP");
            // The static step in Cube.frd has displacement in increment 1 but only stress in increment 2.
            Assert.Equal(new int[] { 0, 1 }, results.GetExistingIncrementIds("Turned", "U2", 1)[1]);
            Assert.Equal(DataTypeEnum.Vector, results.GetFieldDataType("Turned"));
            Assert.True(results.DoesFieldContainsAllNecessaryComponents("Turned"));
        }
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SuccessiveRotations_UseBothPartsOfTheParentForPolarValues(bool average)
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "DISP");
            if (average) results.GetResultFieldOutput("Turned").Filter1.Type = FieldResultFilterTypeEnum.Average;
            results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Twice", "Turned", "Axes"));
            FieldData data = results.GetFieldData("Twice", "U1", 2, 1);
            Assert.Equal(-3, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            Assert.Equal(-4, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.Equal(5, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            Assert.Equal(233.130102, Value(results, data), 4);
        }
        [Fact]
        public void ObliqueAxes_RotateOnlyTheDeviatorAndPreserveTheSourceInvariants()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] names = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            Field stress = new Field("STRESS");
            foreach (string name in names)
            {
                float[] values = new float[results.Mesh.Nodes.Count];
                float value = name == "S12" ? 1 : name == "S23" || name == "S13" ? 0 : 1E8f;
                Array.Fill(values, value);
                stress.AddComponent(name, values);
            }
            stress.ComputeInvariants();
            FieldData data = new FieldData("STRESS", null, 2, 1);
            data.StepType = StepTypeEnum.SteadyStateDynamics;
            data.GlobalIncrementId = 3;
            data.Time = 10;
            results.AddField(data, stress);
            AddField(results, "STRESSI", names, 1, 0, StepTypeEnum.SteadyStateDynamics);
            results.PrepareComplexResults();
            //
            CoordinateSystem axes = new CoordinateSystem("Oblique", false);
            axes.X2.SetEquationFromValue(1);
            axes.Y2.SetEquationFromValue(2);
            axes.Z2.SetEquationFromValue(3);
            axes.X3.SetEquationFromValue(-2);
            axes.Y3.SetEquationFromValue(1);
            axes.Z3.SetEquationFromValue(0);
            results.Mesh.CoordinateSystems.Add(axes.Name, new PmxObjectSerializer().Clone(axes));
            results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Local", "STRESS", axes.Name));
            //
            FieldData local = results.GetFieldData("Local", "S13", 2, 1);
            Assert.Equal(-12 / Math.Sqrt(980), Value(results, local), 6);
            Assert.Equal(2, Value(results, results.GetFieldData("Local", "TRESCA", 2, 1)));
            Assert.Equal(Math.Sqrt(3), Value(results, results.GetFieldData("Local", "MISES", 2, 1)), 6);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.Equal(12 / Math.Sqrt(980), Value(results, local), 6);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 60);
            Assert.Equal(-6 / Math.Sqrt(980), Value(results, local), 6);
            Assert.Equal(1, Value(results, results.GetFieldData("Local", "TRESCA", 2, 1)));
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real, -6)]
        [InlineData(ComplexResultTypeEnum.Imaginary, -2.5)]
        [InlineData(ComplexResultTypeEnum.RealAtAngle, 2.5)]
        [InlineData(ComplexResultTypeEnum.Magnitude, 6.5)]
        [InlineData(ComplexResultTypeEnum.Phase, 202.619865)]
        public void MaterialAxes_RotateBothPartsBeforeComputingTheSelectedView(ComplexResultTypeEnum mode, double expected)
        {
            FeResults results = CreateResults();
            double a = Math.Sqrt(0.5);
            ShellResultData shell = new ShellResultData();
            shell.Elements.Add(1, new ShellResultElement(1, "Plate", 1, "Ply", new double[] { a, a, 0 },
                                                         new double[] { -a, a, 0 }, new double[] { 0, 0, 1 }));
            results.ShellResultData = shell;
            results.AddResultFieldOutput(new ResultFieldOutputMaterialAxes("Local", "STRESS"));
            //
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Ply", null, RegionTypeEnum.Selection,
                                                                                   "Local", new string[] { "S12" });
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.ComplexResultType = mode;
            output.ComplexAngleDeg = 90;
            output.CreationIds = new int[] { 9 };
            HistoryResultSet history = results.GetHistorySetFromResultHistoryOutput(output);
            double value = Assert.Single(history.Fields["Local"].Components["S12"].Entries["9"].Values);
            Assert.Equal(expected, value, 4);
            Assert.Equal(ComplexResultTypeEnum.Real, results.ComplexResultType);
            results.SetComplexResultTypeAndAngle(mode, 90);
            Assert.Equal(expected, Value(results, results.GetFieldData("Local", "S12", 2, 1)), 4);
            Assert.Equal(mode == ComplexResultTypeEnum.Real || mode == ComplexResultTypeEnum.RealAtAngle,
                         results.FieldExists("Local", "MISES", 2, 1));
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Max)]
        [InlineData(ComplexResultTypeEnum.Min)]
        public void MaterialAxes_ExtremaFollowTheAverageTensorAtASharedNode(ComplexResultTypeEnum mode)
        {
            FeResults results = CreateMixedShellResults();
            // The common node sees half the uniaxial stress along each in-plane axis, so its Mises value
            // is half the source value at every angle. Node 2 has one element and node 5 has neither.
            results.SetComplexResultTypeAndAngle(mode, 0);
            double global = Value(results, results.GetFieldData("STRESS", "MISES", 2, 1));
            FieldData local = results.GetFieldData("Local", "MISES", 2, 1);
            float[] values = results.GetValues(local, new int[] { 9, 2, 5 });
            Assert.Equal(0.5 * global, values[0], 5);
            Assert.Equal(global, values[1], 5);
            Assert.True(float.IsNaN(values[2]));
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real)]
        [InlineData(ComplexResultTypeEnum.RealAtAngle)]
        [InlineData(ComplexResultTypeEnum.Max)]
        [InlineData(ComplexResultTypeEnum.AngleAtMin)]
        public void MaterialAxes_AfterARotationKeepTheStrainInvariants(ComplexResultTypeEnum mode)
        {
            FeResults results = CreateMixedShellResults();
            AddTurnedField(results, "TOSTRAIN");
            results.AddResultFieldOutput(new ResultFieldOutputMaterialAxes("Ply", "Turned"));
            results.SetComplexResultTypeAndAngle(mode, 90);
            FieldData global = results.GetFieldData("TOSTRAIN", "EQUIVALENT", 2, 1);
            FieldData ply = results.GetFieldData("Ply", "EQUIVALENT", 2, 1);
            float[] local = results.GetValues(ply, new int[] { 9, 2, 5 });
            Assert.NotNull(local);
            double reference = Value(results, global);
            Assert.Equal(mode == ComplexResultTypeEnum.AngleAtMin ? reference : reference / 2, local[0], 5);
            Assert.Equal(reference, local[1], 5);
            Assert.True(float.IsNaN(local[2]));
            Assert.False(results.FieldExists("Ply", "MISES", 2, 1));
        }
        [Fact]
        public void MaterialAxes_RangeSkipsAnUnavailableFirstNode()
        {
            FeResults results = CreateMixedShellResults();
            Field field = results.GetField(results.GetFieldData("Local", "MISES", 2, 1));
            Assert.Equal(6, field.GetComponentMin("MISES"));
            Assert.Equal(12, field.GetComponentMax("MISES"));
            Assert.True(float.IsNaN(field.GetComponentValues("PRINCIPAL_MAX")[0]));
        }
        [Fact]
        public void MaterialAxes_HarmonicCycleUsesOnlyTheConnectedShellElements()
        {
            FeResults results = CreateMixedShellResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            FieldData local = results.GetFieldData("Local", "MISES", 2, 1);
            Field displayed = results.GetField(local);
            string[] requested = new string[] { "S11", "S22", "MISES", "TRESCA", "PRINCIPAL_MAX" };
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Local", requested);
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9, 2, 5 };
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Local"];
            for (int angle = 0; angle <= 360; angle++)
            {
                double a = angle * Math.PI / 180;
                double x = 12 * Math.Cos(a) - 5 * Math.Sin(a);
                Assert.Equal(x / 2, history.Components["S11"].Entries["9"].Values[angle], 4);
                Assert.Equal(x / 2, history.Components["S22"].Entries["9"].Values[angle], 4);
                Assert.Equal(Math.Abs(x / 2), history.Components["MISES"].Entries["9"].Values[angle], 4);
                Assert.Equal(Math.Abs(x), history.Components["TRESCA"].Entries["2"].Values[angle], 4);
                foreach (string component in requested)
                    Assert.True(double.IsNaN(history.Components[component].Entries["5"].Values[angle]), component);
            }
            Assert.Same(displayed, results.GetField(local));
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Fact]
        public void ShellHistory_RetainsTheDisplayedStressAndUsesTheFilteredSourceAtEveryAngle()
        {
            FeResults results = CreateMixedShellResults();
            CoordinateSystem axes = new CoordinateSystem("Identity", false);
            results.Mesh.CoordinateSystems.Add(axes.Name, new PmxObjectSerializer().Clone(axes));
            var rotation = new ResultFieldOutputCoordinateSystemTransform("Filtered", "STRESS", axes.Name);
            rotation.Filter1.Type = FieldResultFilterTypeEnum.Average;
            results.AddResultFieldOutput(rotation);
            results.AddResultFieldOutput(new ResultFieldOutputShellPlaneStress("Plane", "Filtered"));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            FieldData data = results.GetFieldData("STRESS", "S11", 2, 1);
            Field displayed = results.GetField(data);
            string[] requested = new string[] { "S11", "S22", "PRINCIPAL_MAX", "SHEAR_MAX" };
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Plane", requested);
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9 };
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Plane"];
            foreach (int angle in new int[] { 0, 90, 180, 270, 360 })
            {
                double x = angle == 90 ? -5 : angle == 180 ? -12 : angle == 270 ? 5 : 12;
                Assert.Equal(x / 2, history.Components["S11"].Entries["9"].Values[angle]);
                Assert.Equal(x / 2, history.Components["S22"].Entries["9"].Values[angle]);
                Assert.Equal(x / 2, history.Components["PRINCIPAL_MAX"].Entries["9"].Values[angle]);
                Assert.Equal(0, history.Components["SHEAR_MAX"].Entries["9"].Values[angle]);
            }
            Assert.Same(displayed, results.GetField(data));
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Fact]
        public void PlyFailureHistory_ChangesFailureModeAndCriticalLayerWithTheLoadSign()
        {
            FeResults results = CreateMixedShellResults();
            ShellResultData shell = new ShellResultData();
            shell.Elements.Add(1, new ShellResultElement(1, "Plate", 1, "Ply", new double[] { 1, 0, 0 },
                                                         new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 }));
            shell.Elements.Add(2, new ShellResultElement(1, "Plate", 2, "Ply", new double[] { 0, 1, 0 },
                                                         new double[] { -1, 0, 0 }, new double[] { 0, 0, 1 }));
            shell.PlyStrengths["Ply"] = new PlyStrength(24, 12, 12, 24, 8, 8, -0.5);
            results.ShellResultData = shell;
            results.AddResultFieldOutput(new ResultFieldOutputCompositeFailure("Failure", "STRESS",
                                                                              CompositeFailureCriterionEnum.MaxStress));
            string[] requested = new string[] { "FAILURE_INDEX", "RESERVE_FACTOR", "MODE", "MAX_FAILURE_INDEX",
                                                "CRITICAL_LAYER", "MIN_RESERVE_FACTOR" };
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Failure", requested);
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 2, 5 };
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Failure"];
            // Node 2 belongs only to ply one. The second ply limits tension, the first limits compression.
            Assert.Equal(0.5, history.Components["FAILURE_INDEX"].Entries["2"].Values[0]);
            Assert.Equal(1, history.Components["FAILURE_INDEX"].Entries["2"].Values[180]);
            Assert.Equal(1, history.Components["MODE"].Entries["2"].Values[0]);
            Assert.Equal(2, history.Components["MODE"].Entries["2"].Values[180]);
            Assert.Equal(2, history.Components["CRITICAL_LAYER"].Entries["2"].Values[0]);
            Assert.Equal(1, history.Components["CRITICAL_LAYER"].Entries["2"].Values[180]);
            Assert.Equal(1, history.Components["MIN_RESERVE_FACTOR"].Entries["2"].Values[0]);
            foreach (string component in requested)
                Assert.True(double.IsNaN(history.Components[component].Entries["5"].Values[0]));
        }
        [Theory]
        [InlineData(FieldResultFilterTypeEnum.Average, 1)]
        [InlineData(FieldResultFilterTypeEnum.Median, 3)]
        public void FilteredRotation_ComputesPolarComponentsFromTheFilteredPair(FieldResultFilterTypeEnum filter, int expected)
        {
            FeResults results = CreateFilteredResults(filter);
            FieldData data = results.GetFieldData("Filtered", "U1", 2, 1);
            // The neighbours are 3+4i, -3-4i and 3. Their average is 1+0i and component-wise median 3+0i.
            Assert.Equal(expected, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            Assert.Equal(0, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.Equal(expected, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            Assert.Equal(0, Value(results, data));
        }
        [Theory]
        [InlineData(FieldResultFilterTypeEnum.Average)]
        [InlineData(FieldResultFilterTypeEnum.Median)]
        [InlineData(FieldResultFilterTypeEnum.Smooth)]
        public void FilteredRotation_ExtremaMatchTheFilteredCycle(FieldResultFilterTypeEnum filter)
        {
            FeResults results = CreateFilteredResults(filter);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Filtered", new string[] { "ALL", "U1" });
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 1, 2, 3, 9 };
            FieldData data = results.GetFieldData("Filtered", "ALL", 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            Field displayed = results.GetField(data);
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Filtered"];
            Assert.Same(displayed, results.GetField(data));
            Assert.Equal(31, results.ComplexAngleDeg);
            foreach (int id in output.CreationIds)
            {
                List<double> values = history.Components["ALL"].Entries[id.ToString()].Values;
                Assert.Equal(361, values.Count);
                int max = 0;
                int min = 0;
                for (int j = 1; j < values.Count; j++)
                {
                    if (values[j] > values[max]) max = j;
                    if (values[j] < values[min]) min = j;
                }
                if (id == 9 && filter == FieldResultFilterTypeEnum.Average)
                {
                    Assert.Equal(138, max);
                    Assert.Equal(37, min);
                    Assert.Equal(1, history.Components["U1"].Entries["9"].Values[0]);
                }
                int[] selection = new int[] { id };
                results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Max, 0);
                Assert.Equal(values[max], results.GetValues(data, selection)[0]);
                results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.AngleAtMax, 0);
                Assert.Equal(max, results.GetValues(data, selection)[0]);
                results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Min, 0);
                Assert.Equal(values[min], results.GetValues(data, selection)[0]);
                results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.AngleAtMin, 0);
                Assert.Equal(min, results.GetValues(data, selection)[0]);
            }
        }
        [Fact]
        public void FilteredRotation_SingleNodeIncludesNeighboursAcrossBothFilters()
        {
            FeResults results = CreateFilteredResults(FieldResultFilterTypeEnum.Average);
            var second = new ResultFieldOutputCoordinateSystemTransform("Second", "Filtered", "Identity");
            second.Filter1.Type = FieldResultFilterTypeEnum.Smooth;
            second.Filter1.NumberOfIterations = 2;
            second.Filter2.Type = FieldResultFilterTypeEnum.Median;
            results.AddResultFieldOutput(second);
            string[] components = new string[] { "ALL", "U1" };
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Second", components);
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9 };
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Second"];
            foreach (int angle in new int[] { 0, 10, 87, 90, 133, 225, 270, 350, 360 })
            {
                results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, angle);
                foreach (string component in components)
                {
                    FieldData data = results.GetFieldData("Second", component, 2, 1);
                    Assert.Equal(Value(results, data), history.Components[component].Entries["9"].Values[angle]);
                }
            }
        }
        [Fact]
        public void RotatedHistory_RotatesTheSelectedComponentsAndLeavesTheDisplayedFieldIntact()
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "STRESS");
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            FieldData local = results.GetFieldData("Turned", "S22", 2, 1);
            Field displayed = results.GetField(local);
            string[] requested = new string[] { "S22", "MISES", "S11", "TRESCA" };
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Turned", requested);
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9, 1 };
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Turned"];
            //
            foreach (string id in new string[] { "9", "1" })
            {
                for (int angle = 0; angle <= 360; angle++)
                {
                    double radians = Math.PI * angle / 180;
                    double axial = 12 * Math.Cos(radians) - 5 * Math.Sin(radians);
                    Assert.Equal(0, history.Components["S11"].Entries[id].Values[angle]);
                    Assert.InRange(Math.Abs(axial - history.Components["S22"].Entries[id].Values[angle]), 0, 1E-5);
                    Assert.InRange(Math.Abs(Math.Abs(axial) - history.Components["MISES"].Entries[id].Values[angle]), 0, 1E-5);
                    Assert.InRange(Math.Abs(Math.Abs(axial) - history.Components["TRESCA"].Entries[id].Values[angle]), 0, 1E-5);
                }
            }
            Assert.Equal(31, results.ComplexAngleDeg);
            Assert.Same(displayed, results.GetField(local));
        }
        [Fact]
        public void RotatedStress_HistoryUsesTheSourceAtEachAngle()
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "STRESS");
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 30);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("History", null, RegionTypeEnum.Selection,
                                                                                   "Turned", new string[] { "S22" });
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9 };
            results.AddResultHistoryOutput(output);
            HistoryResultEntries curve = results.GetHistoryResultSet("History").Fields["Turned"].Components["S22"].Entries["9"];
            Assert.Equal(361, curve.Values.Count);
            Assert.Equal(12, curve.Values[0], 5);
            Assert.Equal(-5, curve.Values[90], 5);
            Assert.Equal(-12, curve.Values[180], 5);
            Assert.Equal(30, results.ComplexAngleDeg);
            Assert.Equal(6 * Math.Sqrt(3) - 2.5, Value(results, results.GetFieldData("Turned", "S22", 2, 1)), 4);
        }
        [Fact]
        public void Envelope_TracksThePhaseAcrossIncrements()
        {
            FeResults results = CreateResults();
            results.AddResultFieldOutput(new ResultFieldOutputEnvelope("Peak", "DISP", "U1"));
            FieldData peak = results.GetFieldData("Peak", "MAX", 2, 1);
            Assert.Equal(6, Value(results, peak));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90, peak);
            FieldData minimum = results.GetFieldData("Peak", "MIN", 2, 1);
            Assert.Equal(-8, Value(results, minimum), 5);
        }
        [Fact]
        public void Equation_TracksThePhaseOfItsSource()
        {
            FeResults results = CreateResults();
            ResultFieldOutputEquation equation = new ResultFieldOutputEquation("Doubled", "=2*DISP.U1");
            equation.SetParentNames(new string[] { "DISP" });
            results.AddResultFieldOutput(equation);
            FieldData doubled = results.GetFieldData("Doubled", "VALUE", 2, 1);
            Assert.Equal(6, Value(results, doubled));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal(-8, Value(results, doubled), 5);
        }
        [Theory]
        [InlineData("Doubled", "VALUE", -8, -16)]
        [InlineData("Squared", "VALUE", 64, 256)]
        [InlineData("Peak", "MIN", -8, -8)]
        public void DerivedHistory_AtAnAngleUsesTheInstantaneousSources(string field, string component, double first, double second)
        {
            FeResults results = CreateResults();
            ResultFieldOutputEquation equation = new ResultFieldOutputEquation("Doubled", "=2*DISP.U1");
            equation.SetParentNames(new string[] { "DISP" });
            results.AddResultFieldOutput(equation);
            ResultFieldOutputEquation squared = new ResultFieldOutputEquation("Squared", "=Doubled.VALUE*Doubled.VALUE");
            squared.SetParentNames(new string[] { "Doubled" });
            results.AddResultFieldOutput(squared);
            results.AddResultFieldOutput(new ResultFieldOutputEnvelope("Peak", "DISP", "U1"));
            //
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   field, new string[] { component });
            output.CreationIds = new int[] { 9 };
            output.ComplexResultType = ComplexResultTypeEnum.RealAtAngle;
            output.ComplexAngleDeg = 90;
            HistoryResultSet history = results.GetHistorySetFromResultHistoryOutput(output);
            HistoryResultEntries values = history.Fields[field].Components[component].Entries["9"];
            Assert.Equal(new double[] { 10, 20 }, values.Time);
            Assert.Equal(new double[] { first, second }, values.Values);
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Fact]
        public void ReplacingRotation_RecomputesBothIncrementsAndReturnsTheActiveValueOnTheFirstRead()
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "DISP");
            FieldData view = results.GetFieldData("Turned", "U2", 2, 1);
            Assert.Equal(-3, Value(results, view));
            foreach (ComplexResultTypeEnum mode in new ComplexResultTypeEnum[] { ComplexResultTypeEnum.Real,
                                                                                 ComplexResultTypeEnum.RealAtAngle })
            {
                for (int increment = 1; increment <= 2; increment++)
                {
                    ResultHistoryOutputFromField output = new ResultHistoryOutputFromField(mode.ToString() + increment, null,
                                                                                           RegionTypeEnum.Selection, "Turned",
                                                                                           new string[] { "U2" });
                    output.StepId = 2;
                    output.StepIncrementId = increment;
                    output.ComplexResultType = mode;
                    output.ComplexAngleDeg = mode == ComplexResultTypeEnum.Real ? 0 : 90;
                    output.CreationIds = new int[] { 9 };
                    results.AddResultHistoryOutput(output);
                }
            }
            //
            CoordinateSystem axes = new CoordinateSystem("Reverse", false);
            axes.X2.SetEquationFromValue(0);
            axes.Y2.SetEquationFromValue(-1);
            axes.X3.SetEquationFromValue(1);
            axes.Y3.SetEquationFromValue(0);
            results.Mesh.CoordinateSystems.Add(axes.Name, new PmxObjectSerializer().Clone(axes));
            results.ReplaceResultFieldOutput("Turned", new ResultFieldOutputCoordinateSystemTransform("Turned", "DISP", axes.Name));
            double first = Value(results, view);
            for (int increment = 1; increment <= 2; increment++)
            {
                HistoryResultComponent real = results.GetHistoryResultComponent("Real" + increment, "Turned", "U2");
                HistoryResultComponent angle = results.GetHistoryResultComponent("RealAtAngle" + increment, "Turned", "U2");
                Assert.Equal(3 * increment, real.Entries["9"].Values[0]);
                Assert.Equal(-4 * increment, angle.Entries["9"].Values[0]);
            }
            Assert.Equal(ComplexResultTypeEnum.Real, results.ComplexResultType);
            Assert.Equal(3, first);
            Assert.Equal(first, Value(results, view));
        }
        [Fact]
        public void ReadingADerivedFieldAfterReopening_KeepsSavedHistories()
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "DISP");
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("RealValue", null, RegionTypeEnum.Selection,
                                                                                   "Turned", new string[] { "U2" });
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.CreationIds = new int[] { 9 };
            results.AddResultHistoryOutput(output);
            output = new PmxObjectSerializer().Clone(output);
            output.Name = "Cycle";
            output.Harmonic = true;
            results.AddResultHistoryOutput(output);
            //
            FeResults restored = RoundTrip(results);
            HistoryResultSet saved = restored.GetHistoryResultSet("RealValue");
            FieldData local = restored.GetFieldData("Turned", "U2", 2, 1);
            Assert.Equal(-3, Value(restored, local));
            Assert.Equal(-3, Value(restored, local));
            Assert.Same(saved, restored.GetHistoryResultSet("RealValue"));
            Assert.Equal(-3, saved.Fields["Turned"].Components["U2"].Entries["9"].Values[0]);
        }
        [Theory]
        [InlineData(OutputNodeCoordinatesEnum.Deformed)]
        [InlineData(OutputNodeCoordinatesEnum.Undeformed)]
        public void HarmonicCoordinates_FollowTheStressAnglesFromAPhaseView(OutputNodeCoordinatesEnum coordinates)
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "STRESS", new string[] { "MISES" });
            output.StepId = 2;
            output.StepIncrementId = 2;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9 };
            output.OutputNodeCoordinates = coordinates;
            HistoryResultSet history = results.GetHistorySetFromResultHistoryOutput(output);
            HistoryResultEntries stress = history.Fields["STRESS"].Components["MISES"].Entries["9"];
            HistoryResultEntries x = history.Fields["COORDINATES"].Components["X"].Entries["9"];
            HistoryResultEntries z = history.Fields["COORDINATES"].Components["Z"].Entries["9"];
            Assert.Equal(361, stress.Values.Count);
            Assert.Equal(stress.Time, x.Time);
            Assert.Equal(stress.Time, z.Time);
            for (int angle = 0; angle <= 360; angle++)
            {
                double radians = Math.PI * angle / 180;
                double u = coordinates == OutputNodeCoordinatesEnum.Deformed ? 6 * Math.Cos(radians) - 8 * Math.Sin(radians) : 0;
                Assert.InRange(Math.Abs(-1.5 + u - x.Values[angle]), 0, 1E-6);
                Assert.Equal(1, z.Values[angle]);
            }
            Assert.Equal(ComplexResultTypeEnum.Phase, results.ComplexResultType);
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.RealAtAngle, -4)]
        [InlineData(ComplexResultTypeEnum.Magnitude, 3)]
        [InlineData(ComplexResultTypeEnum.Phase, 3)]
        public void DeformedCoordinates_UseTheRequestedViewAndSkipStaticSteps(ComplexResultTypeEnum mode, double expected)
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 180);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Response", null, RegionTypeEnum.Selection,
                                                                                   "STRESS", new string[] { "S11" });
            output.ComplexResultType = mode;
            output.ComplexAngleDeg = 90;
            output.CreationIds = new int[] { 9 };
            output.OutputNodeCoordinates = OutputNodeCoordinatesEnum.Deformed;
            HistoryResultSet history = results.GetHistorySetFromResultHistoryOutput(output);
            HistoryResultEntries x = history.Fields["COORDINATES"].Components["X"].Entries["9"];
            Assert.Equal(new double[] { 10, 20 }, history.Fields["STRESS"].Components["S11"].Entries["9"].Time);
            Assert.Equal(new double[] { 10, 20 }, x.Time);
            Assert.Equal(new double[] { -1.5 + expected, -1.5 + 2 * expected }, x.Values);
            Assert.Equal(180, results.ComplexAngleDeg);
        }
        [Fact]
        public void RealHistory_FromAPhaseView_FindsTheVectorInvariant()
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Norm", null, RegionTypeEnum.Selection,
                                                                                   "DISP", new string[] { "ALL", "U1" });
            output.StepId = 2;
            output.CreationIds = new int[] { 9 };
            HistoryResultSet history = results.GetHistorySetFromResultHistoryOutput(output);
            Assert.Equal(new double[] { 3, 6 }, history.Fields["DISP"].Components["ALL"].Entries["9"].Values);
            Assert.Equal(new double[] { 3, 6 }, history.Fields["DISP"].Components["U1"].Entries["9"].Values);
            Assert.Equal(ComplexResultTypeEnum.Phase, results.ComplexResultType);
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Phase, "U1")]
        [InlineData(ComplexResultTypeEnum.AngleAtMax, "ALL")]
        public void CyclicFrequency_AngleUsesDegrees(ComplexResultTypeEnum mode, string component)
        {
            FeResults results = CreateResults(StepTypeEnum.Frequency);
            results.SetComplexResultTypeAndAngle(mode, 0);
            Assert.Equal(StringAngleDegConverter.GetUnitAbbreviation(), results.GetFieldUnitAbbreviation("DISP", component, 2, 1));
            Assert.Equal("mm", results.GetFieldUnitAbbreviation("DISP", "U1", 1, 1));
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real)]
        [InlineData(ComplexResultTypeEnum.Phase)]
        [InlineData(ComplexResultTypeEnum.Max)]
        [InlineData(ComplexResultTypeEnum.AngleAtMin)]
        public void ShellDefinitions_UseTheStoredTensorRegardlessOfView(ComplexResultTypeEnum mode)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] strain = new string[] { "E11", "E22", "E33", "E12", "E23", "E13" };
            AddField(results, "TOSTRAIN", strain, 1, 12, StepTypeEnum.SteadyStateDynamics, 1);
            AddField(results, "TOSTRAII", strain, 1, 5, StepTypeEnum.SteadyStateDynamics, 1);
            results.PrepareComplexResults();
            AddTurnedField(results, "TOSTRAIN");
            results.SetComplexResultTypeAndAngle(mode, 0);
            foreach (string name in new string[] { "TOSTRAIN", "Turned" })
            {
                Assert.True(results.IsShellSourceField(name));
                Assert.True(results.IsShellQuantityValid(name, ShellInPlaneQuantityEnum.Strain));
                Assert.False(results.IsShellQuantityValid(name, ShellInPlaneQuantityEnum.Stress));
            }
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real, "F1")]
        [InlineData(ComplexResultTypeEnum.Phase, "F1")]
        [InlineData(ComplexResultTypeEnum.Max, "ALL")]
        [InlineData(ComplexResultTypeEnum.AngleAtMax, "ALL")]
        public void RotatedHistory_IsValidEvenWhenTheViewHidesAComponent(ComplexResultTypeEnum mode, string component)
        {
            FeResults results = CreateForceResults();
            AddTurnedField(results, "FORC");
            var output = new ResultHistoryOutputFromField("History", null, RegionTypeEnum.Selection, "Turned",
                                                          new string[] { "F1", "ALL" });
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9 };
            results.AddResultHistoryOutput(output);
            results.SetComplexResultTypeAndAngle(mode, 0);
            Assert.Empty(results.CheckValidity(new System.Collections.Generic.List<Tuple<NamedClass, string>>()));
            Assert.Contains(component, results.GetFieldComponentNames("Turned"));
            Assert.Equal(mode, results.ComplexResultType);
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real, ComplexResultTypeEnum.Phase)]
        [InlineData(ComplexResultTypeEnum.Phase, ComplexResultTypeEnum.Real)]
        public void RotatedUnits_FollowTheDisplayedRepresentation(ComplexResultTypeEnum initial, ComplexResultTypeEnum mode)
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(initial, 0);
            AddTurnedField(results, "DISP");
            results.SetComplexResultTypeAndAngle(mode, 0);
            string expected = mode == ComplexResultTypeEnum.Real ? "mm" : StringAngleDegConverter.GetUnitAbbreviation();
            FieldData data = results.GetFieldData("Turned", "U2", 2, 1);
            Assert.Equal(expected, results.GetFieldUnitAbbreviation(data));
            Assert.Equal(expected, results.GetFieldUnitAbbreviation("Turned", "U2", 2, 1));
        }
        [Fact]
        public void SavedRotations_DiscardLegacyPlaceholdersWhereNoSourceExists()
        {
            FeResults results = CreateForceResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            AddTurnedField(results, "FORC");
            // Previous versions created a field in every increment, even when FORC existed only in step 2.
            FieldData missing = results.GetFieldData("DISP", "U1", 1, 1);
            missing.Name = "Turned";
            Field placeholder = new Field("Turned");
            placeholder.DataState = DataStateEnum.UpdateResultFieldOutput;
            foreach (string component in new string[] { "F1", "F2", "F3" })
                placeholder.AddComponent(component, new float[results.Mesh.Nodes.Count]);
            results.AddField(missing, placeholder);
            FieldData existing = results.GetFieldData("Turned", "F2", 2, 1);
            existing.Unit = StringAngleDegConverter.GetUnitAbbreviation();
            Field stored = results.GetField(existing, false);
            stored.Complex = false;
            stored.DataType = DataTypeEnum.None;
            results.ReplaceOrAddField(existing, stored);
            //
            FeResults restored = RoundTrip(results);
            Assert.Null(restored.GetField(missing, false));
            Assert.Equal(DataTypeEnum.Vector, restored.GetFieldDataType("Turned"));
            Assert.True(restored.DoesFieldContainsAllNecessaryComponents("Turned"));
            Assert.Equal(ComplexResultTypeEnum.Phase, restored.ComplexResultType);
            restored.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Real, 0);
            FieldData real = restored.GetFieldData("Turned", "F2", 2, 1);
            Assert.Equal("N", restored.GetFieldUnitAbbreviation(real));
            Assert.Equal(-3, Value(restored, real), 5);
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void HistoryEquation_RejectsMissingOrMisalignedSamplesBeforeAddingTheResult(bool missing)
        {
            FeResults results = CreateSweeps();
            HistoryResultComponent component = results.GetHistoryResultComponent("Response", "DISP", "U1");
            HistoryResultEntries second = new HistoryResultEntries("6", false);
            second.Add(120, 10);
            if (!missing) second.Add(150, 20);
            second.Add(120, 30);
            second.Add(140, 40);
            component.Entries.Add(second.Name, second);
            var equation = new ResultHistoryOutputFromEquation("Doubled", "=2 * Response.DISP.U1");
            string error = results.CheckResultHistoryOutputEquation(equation.Equation, out _, out _);
            Assert.Contains("time", error);
            Assert.Throws<CaeException>(() => results.AddResultHistoryOutput(equation));
            Assert.False(results.ContainsResultHistoryOutput("Doubled"));
        }
        [Fact]
        public void HarmonicHistory_DerivedCurvesKeepTheAngleAxis()
        {
            FeResults results = CreateSweeps();
            results.GetHistoryResultSet("Response").Harmonic = true;
            var a = new HistoryResultData("Response", "DISP", "U1");
            var b = new HistoryResultData("Response", "DISP", "U2");
            results.AddResultHistoryOutput(new ResultHistoryOutputFromEquation("Doubled", "=2 * Response.DISP.U1"));
            results.AddResultHistoryOutput(new ResultHistoryOutputFromMergedHistories("Both", a, b, null, null));
            var equation = new HistoryResultData("Doubled", "EQUATION", "VALUE");
            results.AddResultHistoryOutput(new ResultHistoryOutputFromExtractedEntry("Pick", equation, "9"));
            HistoryResultData[] outputs = new HistoryResultData[]
            {
                equation, new HistoryResultData("Both", "MERGED", "VALUE"), new HistoryResultData("Pick", "EXTRACTED", "VALUE")
            };
            foreach (HistoryResultData data in outputs)
            {
                results.GetHistoryOutputData(data, out string[] headings, out object[][] rows, true);
                Assert.Equal("Angle [" + StringAngleDegConverter.GetUnitAbbreviation() + "]", headings[0]);
                Assert.Equal(4, rows.Length);
                Assert.Equal(120.0, rows[2][0]);
            }
        }
        [Fact]
        public void HistoryPersistence_LeavesMissingNodeSamplesEmpty()
        {
            FeResults results = CreateSweeps();
            HistoryResultComponent component = results.GetHistoryResultComponent("Response", "DISP", "U1");
            component.Entries.Add("6", new HistoryResultEntries("6", false));
            FeResults restored = RoundTrip(results);
            HistoryResultComponent saved = restored.GetHistoryResultComponent("Response", "DISP", "U1");
            Assert.Empty(saved.Entries["6"].Values);
            Assert.Empty(saved.Entries["6"].Time);
            Assert.Equal(4, saved.Entries["9"].Time.Count);
        }
        [Theory]
        [InlineData(true, HistoryResultFilterTypeEnum.Average)]
        [InlineData(false, HistoryResultFilterTypeEnum.Average)]
        [InlineData(true, HistoryResultFilterTypeEnum.Sum)]
        [InlineData(false, HistoryResultFilterTypeEnum.Sum)]
        public void ReducedHistory_UsesOnlyTheSelectedValidSamplesAtEachAngle(bool shell, HistoryResultFilterTypeEnum reduction)
        {
            FeResults results = shell ? CreateMixedShellResults() : CreateFilteredResults(FieldResultFilterTypeEnum.Smooth);
            if (shell) results.AddResultFieldOutput(new ResultFieldOutputShellPlaneStress("Plane", "STRESS"));
            string field = shell ? "Plane" : "Filtered";
            string[] names = shell ? new string[] { "S11", "PRINCIPAL_MAX" } : new string[] { "U1", "ALL" };
            var output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection, field, names);
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9, 2 };
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            HistoryResultField original = results.GetHistorySetFromResultHistoryOutput(output).Fields[field];
            output.Filter1 = new HistoryResultFilter { Type = reduction, Option = HistoryResultFilter.Rows };
            output.CreationIds = new int[] { 9, 2, 123456 };
            HistoryResultField reduced = results.GetHistorySetFromResultHistoryOutput(output).Fields[field];
            int divisor = reduction == HistoryResultFilterTypeEnum.Sum ? 1 : 2;
            foreach (string name in names)
            {
                CaeGlobals.OrderedDictionary<string, HistoryResultEntries> entries = original.Components[name].Entries;
                HistoryResultEntries aggregate = Assert.Single(reduced.Components[name].Entries).Value;
                Assert.Equal(reduction.ToString(), aggregate.Name);
                Assert.Equal(361, aggregate.Values.Count);
                for (int i = 0; i <= 360; i++)
                {
                    Assert.Equal(i, aggregate.Time[i]);
                    Assert.Equal((entries["9"].Values[i] + entries["2"].Values[i]) / divisor, aggregate.Values[i]);
                }
            }
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Theory]
        [InlineData(1, 3)]
        [InlineData(2, 3)]
        [InlineData(2, 10)]
        public void FilteredHistory_ExpandsTheRequiredNeighbourhoodOncePerPass(int layers, int passes)
        {
            FeResults results = CreateFilteredResults(FieldResultFilterTypeEnum.Average);
            int[] nodes = new int[] { 1, 2, 3, 4, 5, 6, 7, 9 };
            results.Mesh.Elements.Clear();
            for (int i = 1; i < nodes.Length; i++)
                results.Mesh.Elements.Add(i, new LinearBeamElement(i, new int[] { nodes[i - 1], nodes[i] }));
            FieldResultFilter filter = results.GetResultFieldOutput("Filtered").Filter1;
            filter.NumberOfNeighbouringLayers = layers;
            filter.NumberOfIterations = passes;
            var output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection, "Filtered", new string[] { "U1" });
            output.StepId = 2;
            output.StepIncrementId = 1;
            output.Harmonic = true;
            output.CreationIds = new int[] { 9 };
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Filtered"];
            List<double> actual = history.Components["U1"].Entries["9"].Values;
            Assert.Equal(361, actual.Count);
            // On a line the contributing nodes are all positions at distance 1 through layers.
            for (int angle = 0; angle <= 360; angle++)
            {
                double c = Math.Cos(angle * Math.PI / 180);
                double s = Math.Sin(angle * Math.PI / 180);
                double[] values = new double[] { 3 * c - 4 * s, -3 * c + 4 * s, 3 * c, 0, 0, 0, 0, c - 2 * s };
                for (int pass = 0; pass < passes; pass++)
                {
                    double[] next = new double[nodes.Length];
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        int count = 0;
                        for (int j = 0; j < nodes.Length; j++)
                        {
                            if (i == j || Math.Abs(i - j) > layers) continue;
                            next[i] += values[j];
                            count++;
                        }
                        next[i] /= count;
                    }
                    values = next;
                }
                Assert.InRange(Math.Abs(values[7] - actual[angle]), 0, 1E-6);
            }
        }
        [Fact]
        public void Equation_DoesNotReturnTheLastDisplayedNormWhenTheCurrentViewHasNone()
        {
            FeResults results = CreateForceResults();
            var equation = new ResultFieldOutputEquation("Doubled", "=2*FORC.ALL");
            equation.SetParentNames(new string[] { "FORC" });
            results.AddResultFieldOutput(equation);
            FieldData data = results.GetFieldData("Doubled", "VALUE", 2, 1);
            Assert.Equal(6, Value(results, data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            Assert.Null(results.GetValues(data, new int[] { 9 }));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal(8, Value(results, data));
        }
        [Fact]
        public void Equation_SkipsIncrementsWithoutEveryInput()
        {
            FeResults results = CreateResults();
            var equation = new ResultFieldOutputEquation("Both", "=DISP.U1 + STRESS.S11");
            equation.SetParentNames(new string[] { "DISP", "STRESS" });
            results.AddResultFieldOutput(equation);
            var output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection, "Both", new string[] { "VALUE" });
            output.CreationIds = new int[] { 9 };
            HistoryResultSet history = results.GetHistorySetFromResultHistoryOutput(output);
            HistoryResultEntries values = history.Fields["Both"].Components["VALUE"].Entries["9"];
            Assert.Equal(new double[] { 10, 20 }, values.Time);
            Assert.Equal(new double[] { 15, 30 }, values.Values);
            foreach (int increment in new int[] { 1, 2 })
                Assert.Null(results.GetValues(results.GetFieldData("Both", "VALUE", 1, increment), new int[] { 9 }));
        }
        [Fact]
        public void Envelope_UsesAvailableInvariantsWhenTheLastIncrementHasNone()
        {
            FeResults results = CreateResults();
            var envelope = new ResultFieldOutputEnvelope("Peak", "DISP", "ALL");
            results.AddResultFieldOutput(envelope);
            FieldData peak = results.GetFieldData("Peak", "MAX", 2, 1);
            Assert.Equal(6, Value(results, peak));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            double available = Value(results, results.GetFieldData("DISP", "ALL", 1, 1));
            Assert.Equal(available, Value(results, peak));
        }
        [Fact]
        public void IncompleteEquation_AfterReopeningKeepsSavedSamplesUntilTheInputsAreRepaired()
        {
            FeResults results = CreateSweeps();
            var equation = new ResultHistoryOutputFromEquation("Doubled", "=2 * Response.DISP.U1");
            results.AddResultHistoryOutput(equation);
            HistoryResultComponent component = results.GetHistoryResultComponent("Response", "DISP", "U1");
            HistoryResultEntries second = new HistoryResultEntries("6", false);
            second.Add(120, 10);
            second.Add(120, 30);
            second.Add(140, 40);
            component.Entries.Add(second.Name, second);
            //
            FeResults restored = RoundTrip(results);
            restored.UpdateResultEquations();
            HistoryResultComponent stored = restored.GetHistoryResultComponent("Doubled", "EQUATION", "VALUE");
            Assert.Equal(new double[] { 2, 4, 6, 8 }, stored.Entries["9"].Values);
            Assert.False(restored.GetResultHistoryOutput("Doubled").Valid);
            restored.GetHistoryResultComponent("Response", "DISP", "U1").Entries.Remove("6");
            restored.UpdateResultEquations();
            Assert.True(restored.GetResultHistoryOutput("Doubled").Valid);
        }
        [Fact]
        public void Envelope_LeavesANodeOutsideAllPliesUndefined()
        {
            FeResults results = CreateMixedShellResults();
            results.AddResultFieldOutput(new ResultFieldOutputEnvelope("Peak", "Local", "MISES"));
            foreach (string component in new string[] { "MIN", "MAX", "AVERAGE" })
            {
                FieldData data = results.GetFieldData("Peak", component, 2, 1);
                float[] values = results.GetValues(data, new int[] { 5, 9 });
                Assert.True(float.IsNaN(values[0]), component);
                Assert.True(float.IsFinite(values[1]), component);
            }
        }
        [Fact]
        public void Envelope_FiniteAverageSurvivesIntermediateOverflow()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] vector = new string[] { "F1", "F2", "F3" };
            for (int increment = 1; increment <= 2; increment++)
            {
                AddField(results, "FORC", vector, increment, 1.2E38f, StepTypeEnum.SteadyStateDynamics);
                AddField(results, "FORCI", vector, increment, 0, StepTypeEnum.SteadyStateDynamics);
            }
            results.PrepareComplexResults();
            results.AddResultFieldOutput(new ResultFieldOutputEnvelope("Peak", "FORC", "F1"));
            Assert.Equal((float)(1.5 * 1.2E38f), Value(results, results.GetFieldData("Peak", "AVERAGE", 2, 1)));
        }
        [Theory]
        [InlineData("Peak")]
        [InlineData("Scaled")]
        [InlineData("Limit")]
        public void DerivedCycle_PreservesTheDisplayedFieldAndUsesOnlyTheRequestedComponents(string name)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] components = new string[] { "F1", "F2", "F3" };
            for (int increment = 1; increment <= 2; increment++)
            {
                AddField(results, "FORC", components, increment, 3, StepTypeEnum.SteadyStateDynamics);
                AddField(results, "FORCI", components, increment, 4, StepTypeEnum.SteadyStateDynamics);
            }
            results.PrepareComplexResults();
            MyNCalc.SetParameterValue("Factor", 2.0);
            string[] requested;
            if (name == "Peak")
            {
                results.AddResultFieldOutput(new ResultFieldOutputEnvelope(name, "FORC", "F1"));
                requested = new string[] { "AVERAGE", "MIN", "MAX" };
            }
            else if (name == "Scaled")
            {
                var doubled = new ResultFieldOutputEquation("Doubled", "=Factor*FORC.F1");
                doubled.SetParentNames(new string[] { "FORC" });
                results.AddResultFieldOutput(doubled);
                var scaled = new ResultFieldOutputEquation(name, "=Doubled.VALUE*FORC.ALL");
                scaled.SetParentNames(new string[] { "Doubled", "FORC" });
                results.AddResultFieldOutput(scaled);
                requested = new string[] { "VALUE" };
            }
            else
            {
                var limit = new ResultFieldOutputLimit(name, "FORC", "F1");
                limit.LimitPlotBasedOn = LimitPlotBasedOnEnum.AllElements;
                limit.ItemNameLimit.Add("All elements", 5);
                results.AddResultFieldOutput(limit);
                requested = new string[] { "SAFETY_FACTOR", "RATIO" };
            }
            //
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            FieldData data = results.GetFieldData("FORC", "F1", 2, 1);
            Field displayed = results.GetField(data);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   name, requested);
            output.CreationIds = new int[] { 9, 1 };
            output.Harmonic = true;
            output.StepId = 2;
            output.StepIncrementId = 1;
            CaeGlobals.OrderedDictionary<string, object> parameters = MyNCalc.ExistingParameters;
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields[name];
            foreach (string id in new string[] { "9", "1" })
            {
                for (int angle = 0; angle <= 360; angle++)
                {
                    double a = angle * Math.PI / 180;
                    float x = (float)(3 * Math.Cos(a) - 4 * Math.Sin(a));
                    double Value(string component)
                    {
                        return history.Components[component].Entries[id].Values[angle];
                    }
                    if (name == "Peak")
                    {
                        Assert.Equal(Math.Max(x, 2 * x), Value("MAX"));
                        Assert.Equal(Math.Min(x, 2 * x), Value("MIN"));
                        Assert.Equal(1.5f * x, Value("AVERAGE"));
                    }
                    else if (name == "Scaled") Assert.Equal(2 * x * Math.Abs(x), Value("VALUE"), 4);
                    else
                    {
                        Assert.Equal(x / 5, Value("RATIO"));
                        Assert.Equal(5 / x, Value("SAFETY_FACTOR"));
                    }
                }
            }
            Assert.Equal(31, results.ComplexAngleDeg);
            Assert.Same(displayed, results.GetField(data));
            Assert.Same(parameters, MyNCalc.ExistingParameters);
            Assert.Equal(2.0, MyNCalc.ExistingParameters["Factor"]);
        }
        [Fact]
        public void HarmonicLimit_OriginalResultRowsCanHaveGapsAfterPartRemoval()
        {
            FeResults results = CreateForceResults();
            var remaining = new System.Collections.Generic.Dictionary<int, int>();
            remaining.Add(1, 0);
            remaining.Add(9, 7);
            results.SetMesh(results.Mesh, remaining);
            var limit = new ResultFieldOutputLimit("Limit", "FORC", "F1");
            limit.LimitPlotBasedOn = LimitPlotBasedOnEnum.Parts;
            limit.ItemNameLimit.Add(Assert.Single(results.Mesh.Parts).Key, 5);
            results.AddResultFieldOutput(limit);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Limit", new string[] { "RATIO" });
            output.CreationIds = new int[] { 9 };
            output.Harmonic = true;
            output.StepId = 2;
            output.StepIncrementId = 1;
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Limit"];
            Assert.Equal(0.6f, history.Components["RATIO"].Entries["9"].Values[0]);
            Assert.Equal(-0.8f, history.Components["RATIO"].Entries["9"].Values[90]);
        }
        [Theory]
        [InlineData(true, ComplexResultTypeEnum.Phase)]
        [InlineData(false, ComplexResultTypeEnum.Phase)]
        [InlineData(false, ComplexResultTypeEnum.Real)]
        public void EquationCycle_PreservesTheViewAndParameters(bool factorExists, ComplexResultTypeEnum view)
        {
            FeResults results = CreateForceResults();
            MyNCalc.SetParameterValue("Factor", 2.0);
            var scaled = new ResultFieldOutputEquation("Scaled", "=Factor*FORC.ALL");
            scaled.SetParentNames(new string[] { "FORC" });
            results.AddResultFieldOutput(scaled);
            if (!factorExists) MyNCalc.ExistingParameters = new CaeGlobals.OrderedDictionary<string, object>("Parameters");
            results.SetComplexResultTypeAndAngle(view, 0);
            FieldData data = results.GetFieldData("FORC", "F1", 2, 1);
            Field displayed = results.GetField(data);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Scaled", new string[] { "VALUE" });
            output.CreationIds = new int[] { 9 };
            output.Harmonic = true;
            output.StepId = 2;
            output.StepIncrementId = 1;
            CaeGlobals.OrderedDictionary<string, object> parameters = MyNCalc.ExistingParameters;
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Scaled"];
            HistoryResultEntries curve = history.Components["VALUE"].Entries["9"];
            if (factorExists)
            {
                Assert.Equal(361, curve.Values.Count);
                Assert.Equal(6, curve.Values[0]);
                Assert.Equal(8, curve.Values[90]);
                Assert.Same(displayed, results.GetField(data));
            }
            else Assert.Empty(curve.Values);
            Assert.Same(parameters, MyNCalc.ExistingParameters);
            Assert.Equal(view, results.ComplexResultType);
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void EquationCycle_UndefinedModelInputAgreesWithFieldEvaluation(bool includeZero)
        {
            FeResults results = CreateFilteredResults(FieldResultFilterTypeEnum.None);
            // Node 1 never crosses exactly zero at an integer angle. Node 4 always takes the undefined branch.
            MyNCalc.SetParameterValue("Offset", 2.0);
            var conditional = new ResultFieldOutputEquation("Conditional", "=if(DISP.U1 = 0, Offset, DISP.U1)");
            conditional.SetParentNames(new string[] { "DISP" });
            results.AddResultFieldOutput(conditional);
            MyNCalc.ExistingParameters = new CaeGlobals.OrderedDictionary<string, object>("Parameters");
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "Conditional", new string[] { "VALUE" });
            output.CreationIds = includeZero ? new int[] { 1, 4 } : new int[] { 1 };
            output.Harmonic = true;
            output.StepId = 2;
            output.StepIncrementId = 1;
            HistoryResultField history = results.GetHistorySetFromResultHistoryOutput(output).Fields["Conditional"];
            foreach (var entry in history.Components["VALUE"].Entries)
            {
                Assert.Empty(entry.Value.Values);
                Assert.Empty(entry.Value.Time);
                Assert.Empty(entry.Value.Count);
            }
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.RealAtAngle, -8)]
        [InlineData(ComplexResultTypeEnum.Magnitude, 10)]
        [InlineData(ComplexResultTypeEnum.Phase, 53.130102)]
        public void TimeAnimation_StartingFromAStaticStepKeepsLaterComplexFrames(ComplexResultTypeEnum view, double expected)
        {
            FeResults results = CreateResults();
            BasePart part = Assert.Single(results.Mesh.Parts).Value;
            results.SetComplexResultTypeAndAngle(view, 90);
            FieldData initial = results.GetFieldData("DISP", "U1", 1, 1);
            AnimationFrameSource source = new AnimationFrameSource();
            results.GetTimeIncrementAnimationData(part, initial, 1, out PartExchangeData geometry, out _, source,
                                                  new AnimationFrameSource());
            int last = geometry.NodesAnimation.Length - 1;
            Assert.True(last >= 2);
            NodesExchangeData frame = geometry.NodesAnimation[last];
            Assert.Equal(expected, frame.Values[0], 4);
            //
            // The transformed actor requests the full vector after the original values have been captured.
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            ResultFieldExchangeData vector = source.ResultFieldProvider?.Invoke(last) ?? frame.ResultField;
            Assert.NotNull(vector);
            double[] identity = ResultFieldExchangeData.IdentityTransformation();
            Assert.Equal(expected, vector.GetTransformedValues(identity)[0], 4);
            Assert.Equal(ComplexResultTypeEnum.Imaginary, results.ComplexResultType);
        }
        [Theory]
        [InlineData("ALL")]
        [InlineData("U1")]
        public void VectorPlot_TwoQuarterTurnsRestoreTheGlobalDirection(string component)
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "DISP");
            results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Twice", "Turned", "Axes"));
            FieldData data = results.GetFieldData("Twice", component, 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            int[] ids = new int[] { 9, 1 };
            Assert.True(results.GetVectorValues(data, ids, out double[][] vectors, out float[] magnitudes));
            Assert.Equal(4, magnitudes[0]);
            Assert.Equal(new double[] { -4, 0, 0 }, vectors[0]);
            Assert.True(results.GetPlotVectorsAndMaximum(data, ids, new int[] { 1 }, out double[] packed, out double maximum));
            Assert.Equal(4, maximum);
            Assert.Equal(new double[] { -4, 0, 0 }, packed);
        }
        [Theory]
        [InlineData("S11")]
        [InlineData("PRINCIPAL_MIN")]
        public void TensorPlot_TwoQuarterTurnsPreserveTheAxialStressDirection(string component)
        {
            FeResults results = CreateResults();
            AddTurnedField(results, "STRESS");
            results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Twice", "Turned", "Axes"));
            FieldData data = results.GetFieldData("Twice", component, 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            int[] ids = new int[] { 9, 1 };
            Assert.True(results.GetTensorPlotValues(data, ids, out double[][] axes, out float[] values));
            Assert.Equal(-5, values[0]);
            Assert.Equal(1, Math.Abs(axes[0][0]), 8);
            Assert.True(results.GetPackedTensorPlot(data, ids, _ => new int[] { 1 }, out double[] packed, out _, out double max));
            Assert.Equal(5, max);
            Assert.Equal(1, Math.Abs(packed[0]), 8);
        }
        [Theory]
        [InlineData(0, false)]
        [InlineData(1E8f, false)]
        [InlineData(1E8f, true)]
        [InlineData(1E18f, false)]
        [InlineData(1E18f, true)]
        public void PrincipalPlot_CommonPressureDoesNotChangeThePureShearDirection(float pressure, bool rotated)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] names = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            foreach (string name in new string[] { "STRESS", "STRESSI" })
            {
                Field field = new Field(name);
                for (int i = 0; i < names.Length; i++)
                {
                    float[] values = new float[results.Mesh.Nodes.Count];
                    if (name == "STRESSI") Array.Fill(values, i < 3 ? pressure : i == 3 ? 1 : 0);
                    field.AddComponent(names[i], values);
                }
                field.ComputeInvariants();
                FieldData data = new FieldData(name, null, 2, 1);
                data.StepType = StepTypeEnum.SteadyStateDynamics;
                results.AddField(data, field);
            }
            results.PrepareComplexResults();
            if (rotated)
            {
                // In the local principal basis the two diagonal values round to the same float.
                CoordinateSystem local = new CoordinateSystem("Diagonal", false);
                local.Y2.SetEquationFromValue(1);
                local.X3.SetEquationFromValue(-1);
                results.Mesh.CoordinateSystems.Add(local.Name, new PmxObjectSerializer().Clone(local));
                results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Turned", "STRESS", local.Name));
            }
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 270);
            FieldData maximum = results.GetFieldData(rotated ? "Turned" : "STRESS", "PRINCIPAL_MAX", 2, 1);
            Assert.True(results.GetTensorPlotValues(maximum, new int[] { 9 }, out double[][] axes, out _));
            Assert.NotNull(axes[0]);
            Assert.Equal(0.5, axes[0][0] * axes[0][1], 10);
            Assert.Equal(0, axes[0][2], 10);
        }
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ShellPlot_CombinesMaterialAndCoordinateAxes(bool plane)
        {
            FeResults results = CreateMixedShellResults();
            AddTurnedField(results, "STRESS");
            if (plane) results.AddResultFieldOutput(new ResultFieldOutputShellPlaneStress("Layer", "Turned"));
            else results.AddResultFieldOutput(new ResultFieldOutputMaterialAxes("Layer", "Turned"));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            // Node 4 lies on the second ply only. Its local X is the Y of the previous quarter turn.
            FieldData data = results.GetFieldData("Layer", "S11", 2, 1);
            Assert.True(results.GetTensorPlotValues(data, new int[] { 4, 5 }, out double[][] axes, out float[] values));
            Assert.Equal(-5, values[0]);
            Assert.Equal(1, Math.Abs(axes[0][0]), 8);
            Assert.Null(axes[1]);
        }
        [Fact]
        public void VectorPlot_AnObliqueBasisPreservesTheSmallerComponentsOfTheCompleteVector()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] names = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", names, 1, 0, StepTypeEnum.SteadyStateDynamics);
            AddField(results, "DISPI", names, 1, 1E8f, StepTypeEnum.SteadyStateDynamics);
            Field imaginary = results.GetField(new FieldData("DISPI", null, 2, 1));
            Array.Fill(imaginary.GetComponentValues("U2"), 1);
            imaginary.ComputeInvariants();
            results.PrepareComplexResults();
            CoordinateSystem local = new CoordinateSystem("Diagonal", false);
            local.Y2.SetEquationFromValue(1);
            local.X3.SetEquationFromValue(-1);
            results.Mesh.CoordinateSystems.Add(local.Name, new PmxObjectSerializer().Clone(local));
            results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Turned", "DISP", local.Name));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 270);
            FieldData data = results.GetFieldData("Turned", "ALL", 2, 1);
            Assert.True(results.GetVectorValues(data, new int[] { 9 }, out double[][] vectors, out _));
            Assert.Equal(new double[] { 1E8, 1, 0 }, vectors[0]);
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Real, 3)]
        [InlineData(ComplexResultTypeEnum.RealAtAngle, 4)]
        [InlineData(ComplexResultTypeEnum.Imaginary, 3)]
        [InlineData(ComplexResultTypeEnum.Magnitude, 3)]
        [InlineData(ComplexResultTypeEnum.Phase, 3)]
        [InlineData(ComplexResultTypeEnum.Max, 3)]
        public void DeformationScale_UsesTheDisplayedDisplacementOnce(ComplexResultTypeEnum view, float expected)
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(view, 90);
            Assert.Equal(expected, results.GetMaxDeformation(2, 1));
            Assert.Equal(2 * expected, results.GetMaxDeformation(2, 2));
            Assert.Equal(2 * expected, results.GetMaxDeformation());
            Assert.Equal(-float.MaxValue, results.GetMaxDeformation(2, 9));
        }
        [Fact]
        public void HarmonicScale_UsesThePeakAcrossTheCycleWithoutChangingTheView()
        {
            FeResults results = CreateResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            FieldData data = results.GetFieldData("DISP", "U1", 2, 1);
            Field displayed = results.GetField(data);
            Assert.Equal(5, results.GetMaxHarmonicDeformation(2, 1));
            Assert.Equal(10, results.GetMaxHarmonicDeformation(2, 2));
            Assert.Equal(results.GetMaxDeformation(1, 1), results.GetMaxHarmonicDeformation(1, 1));
            Assert.Equal(ComplexResultTypeEnum.Phase, results.ComplexResultType);
            Assert.Same(displayed, results.GetField(data));
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal(5, results.GetMaxHarmonicDeformation(2, 1));
        }
        [Theory]
        [InlineData(0, 3, 3)]
        [InlineData(0, 4, 4)]
        [InlineData(1, 2, 3.25661654)]
        public void HarmonicScale_AccountsForDifferentComponentPhasesAndIgnoresReferencePoints(float x, float y, double peak)
        {
            FeResults results = CreateResults();
            // The displacement is (3 cos(a) - x sin(a), -y sin(a), 0). The additional row is outside the visible mesh.
            Field imaginary = results.GetField(new FieldData("DISPI", null, 2, 1));
            Array.Fill(imaginary.GetComponentValues("U1"), x);
            Array.Fill(imaginary.GetComponentValues("U2"), y);
            imaginary.GetComponentValues("U1")[6] = 1E8f;
            var lookup = new System.Collections.Generic.Dictionary<int, int>();
            lookup.Add(1, 0);
            lookup.Add(9, 7);
            lookup.Add(999, 6);
            results.SetMesh(results.Mesh, lookup);
            Assert.Equal(peak, results.GetMaxHarmonicDeformation(2, 1), 5);
        }
        [Fact]
        public void DeformationScale_IgnoresRowsFromARemovedPartAndOffMeshPoints()
        {
            FeResults results = CreateFilteredResults(FieldResultFilterTypeEnum.None);
            // Row 7 is the only one still on the mesh. The largest displacement remains in row 0.
            var remaining = new System.Collections.Generic.Dictionary<int, int>();
            remaining.Add(9, 7);
            remaining.Add(999, 5);
            results.SetMesh(results.Mesh, remaining);
            Assert.Equal(1, results.GetMaxDeformation(2, 1));
            Assert.Equal(Math.Sqrt(5), results.GetMaxHarmonicDeformation(2, 1), 5);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal(2, results.GetMaxDeformation(2, 1));
        }
        [Theory]
        [InlineData("DISP", "U1", -4, 3)]
        [InlineData("DISP", "ALL", 4, 0)]
        [InlineData("STRESS", "S11", -5, 6)]
        [InlineData("STRESS", "MISES", 5, 0)]
        [InlineData("STRESS", "PRINCIPAL_MIN", -5, 0)]
        public void HarmonicProbe_ReadsOnlyTheFrameAndKeepsTheDisplayedFields(string name, string component, float expected,
                                                                              int componentCount)
        {
            FeResults results = CreateResults();
            BasePart part = Assert.Single(results.Mesh.Parts).Value;
            part.Offset = new double[] { 7.25, -3.625, 0.125 };
            FieldData data = results.GetFieldData(name, component, 2, 1);
            FieldData displacement = results.GetFieldData("DISP", "U1", 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            Field original = results.GetField(data);
            Field deformation = results.GetField(displacement);
            NodesExchangeData nodes = results.GetHarmonicFrameNodes(part, new int[] { 9, 1, 9 }, data, 0.5f, 90);
            Assert.Equal(new float[] { expected, expected, expected }, nodes.Values);
            Assert.Equal(new float[] { 3.75f, -2.625f, 1.125f }, nodes.FlatCoor[..3]);
            Assert.Equal(nodes.FlatCoor[..3], nodes.FlatCoor[6..]);
            if (componentCount == 0) Assert.Null(nodes.ResultField);
            else
            {
                Assert.Equal(componentCount, nodes.ResultField.ComponentValues.Length);
                Assert.Equal(nodes.Values, nodes.ResultField.ComponentValues[nodes.ResultField.ComponentIndex]);
                Assert.Equal(ResultFieldValueModeEnum.Direct, nodes.ResultField.ValueMode);
            }
            Assert.Same(original, results.GetField(data));
            Assert.Same(deformation, results.GetField(displacement));
            Assert.Equal(ComplexResultTypeEnum.RealAtAngle, results.ComplexResultType);
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Fact]
        public void HarmonicProbe_DerivedOutputRestoresThePreviousAngle()
        {
            FeResults results = CreateResults();
            BasePart part = Assert.Single(results.Mesh.Parts).Value;
            AddTurnedField(results, "DISP");
            FieldData data = results.GetFieldData("Turned", "U2", 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 180);
            NodesExchangeData nodes = results.GetHarmonicFrameNodes(part, new int[] { 9 }, data, 0.5f, 90);
            Assert.Equal(4, Assert.Single(nodes.Values), 5);
            Assert.Equal(-3.5, nodes.FlatCoor[0], 5);
            Assert.Null(nodes.ResultField);
            Assert.Equal(ComplexResultTypeEnum.RealAtAngle, results.ComplexResultType);
            Assert.Equal(180, results.ComplexAngleDeg);
            Assert.Equal(3, Value(results, data), 5);
        }
        [Fact]
        public void StaticDeformationAfterHarmonicStep_UsesItsOwnComponentList()
        {
            FeResults results = CreateForceResults();
            AddField(results, "FORC", new string[] { "F1", "F2", "F3" }, 1, 7, StepTypeEnum.Static, 3);
            results.DeformationFieldOutputName = "Forces";
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Max, 0);
            float[][] forces = results.GetNodalMeshDeformations(3, 1);
            Assert.NotNull(forces);
            Assert.Equal(7, forces[0][0]);
            Assert.Equal(0, forces[1][0]);
        }
        [Fact]
        public void ReferencePoint_UsesItsFittedHarmonicMotionWithoutChangingTheView()
        {
            FeResults results = CreateResults();
            FeReferencePoint point = new FeReferencePoint("Arm", 2, 4, 6);
            point.Motion = new FeReferencePointMotion(new int[] { 9, 1, 2, 3 }, new double[] { 1, 2, 3, 4 },
                                                       new bool[] { true, true, true }, false);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            FieldData data = results.GetFieldData("DISP", "U1", 2, 1);
            Field displayed = results.GetField(data);
            Assert.True(results.TryGetReferencePointDisplacement(point, "DISP", 2, 1, out double[] phase, out bool[] computed));
            Assert.True(computed[0]);
            Assert.Equal(53.130102, phase[0], 5);
            Assert.Equal(5, results.GetDeformedReferencePointCoor(point, 1, 2, 1)[0], 5);
            Assert.Equal(0, results.GetDeformedReferencePointCoor(point, 0.5f, 2, 1, 90)[0], 5);
            Assert.Equal(10, results.GetDeformedReferencePointCoor(point, 1, 2, 2, 270)[0], 5);
            Assert.Same(displayed, results.GetField(data));
            Assert.Equal(ComplexResultTypeEnum.Phase, results.ComplexResultType);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.True(results.TryGetReferencePointDisplacement(point, "DISP", 2, 1, out double[] magnitude, out _));
            Assert.Equal(5, magnitude[0], 5);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.AngleAtMax, 0);
            Assert.True(results.TryGetReferencePointDisplacement(point, "DISP", 2, 1, out _, out _, out double angle));
            Assert.Equal(127, angle);
        }
        [Fact]
        public void ReferencePoint_SmallMotionAtOneNodeRetainsBothHarmonicParts()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] vector = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", vector, 1, 3e-18f, StepTypeEnum.SteadyStateDynamics);
            AddField(results, "DISPI", vector, 1, 4e-18f, StepTypeEnum.SteadyStateDynamics);
            results.PrepareComplexResults();
            FeReferencePoint point = new FeReferencePoint("Tip", -1.5, 1, 1);
            point.Motion = new FeReferencePointMotion(new int[] { 9 }, new double[] { 1 }, new bool[] { true, true, true }, false);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            Assert.True(results.TryGetReferencePointDisplacement(point, "DISP", 2, 1, out double[] phase, out _));
            Assert.Equal(53.130102, phase[0], 4);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.True(results.TryGetReferencePointDisplacement(point, "DISP", 2, 1, out double[] magnitude, out _));
            Assert.Equal(5, magnitude[0] * 1e18, 5);
        }
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void ComplexFrequency_UsesPolarDisplacementOnlyWhenTheImaginaryFieldIsAbsent(bool axisymmetric, bool explicitPair)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            StepTypeEnum type = StepTypeEnum.ComplexFrequency;
            string[] vector = new string[] { "U1", "U2", "U3" };
            AddField(results, "DISP", vector, 1, 3, type);
            if (explicitPair) AddField(results, "DISPI", vector, 1, -4, type);
            AddField(results, "PDISP", new string[] { "MAG1", "MAG2", "MAG3", "PHA1", "PHA2", "PHA3" }, 1, 5, type);
            Field polar = results.GetField(new FieldData("PDISP", null, 2, 1));
            Array.Fill(polar.GetComponentValues("PHA1"), 53.130102f);
            Array.Fill(polar.GetComponentValues("MAG2"), 7);
            Array.Fill(polar.GetComponentValues("PHA2"), -90);
            results.PrepareComplexResults();
            Assert.True(results.ContainsComplexResults());
            double scale = axisymmetric ? 1 / Math.Sqrt(180) : 1;
            if (axisymmetric)
            {
                results.ModelSpace = "Axisymmetric";
                FrdFileReader.ScaleAxisymmetricModesToRevolution(results);
            }
            FieldData x = results.GetFieldData("DISP", "U1", 2, 1);
            FieldData y = results.GetFieldData("DISP", "U2", 2, 1);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal((explicitPair ? 4 : -4) * scale, Value(results, x), 5);
            Assert.Equal((explicitPair ? 0 : 7) * scale, Value(results, y), 5);
            FeResults saved = RoundTrip(results, true);
            Assert.Equal(Value(results, x), Value(saved, x), 5);
            Assert.Equal(Value(results, y), Value(saved, y), 5);
            saved.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.Equal(5 * scale, Value(saved, x), 5);
            //
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Mode.frd");
            FrdFileWriter.Write(path, saved);
            Assert.Equal(explicitPair, File.ReadAllText(path).Contains(" -4  DISPI"));
            FeResults exported = FrdFileReader.Read(path);
            Assert.Equal(3, Value(exported, x), 5);
            exported.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            Assert.Equal(explicitPair ? -4 : 4, Value(exported, x), 4);
        }
        [Fact]
        public void ComplexFrequency_DoesNotInferMissingComponentsFromAnIncompletePolarField()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            AddField(results, "DISP", new string[] { "U1", "U2", "U3" }, 1, 3, StepTypeEnum.ComplexFrequency);
            AddField(results, "PDISP", new string[] { "MAG1", "MAG2", "MAG3" }, 1, 5, StepTypeEnum.ComplexFrequency);
            results.PrepareComplexResults();
            Assert.False(results.ContainsComplexResults());
        }
        [Theory]
        [InlineData(1, 2, "S11", ComplexResultTypeEnum.Real, true, false)]
        [InlineData(1, 2, "S11", ComplexResultTypeEnum.Imaginary, false, false)]
        [InlineData(1, 2, "S11", ComplexResultTypeEnum.Real, false, true)]
        [InlineData(2, 1, "MISES", ComplexResultTypeEnum.Real, true, true)]
        [InlineData(2, 1, "MISES", ComplexResultTypeEnum.Phase, false, false)]
        [InlineData(2, 1, "S11", ComplexResultTypeEnum.Max, false, false)]
        [InlineData(-1, -1, "S11", ComplexResultTypeEnum.Imaginary, false, true)]
        [InlineData(-1, -1, "MISES", ComplexResultTypeEnum.AngleAtMax, false, true)]
        public void ComplexHistory_ValidatesTheSelectedFieldAndIncrementsWithoutChangingTheView(
            int step, int increment, string component, ComplexResultTypeEnum mode, bool harmonic, bool available)
        {
            FeResults results = CreateMixedShellResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 31);
            FieldData data = results.GetFieldData("STRESS", "S11", 2, 1);
            Field displayed = results.GetField(data);
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Wave", null, RegionTypeEnum.Selection,
                                                                                   "STRESS", new string[] { component });
            output.StepId = step;
            output.StepIncrementId = increment;
            output.ComplexResultType = mode;
            output.Harmonic = harmonic;
            Assert.Equal(available, results.GetComplexHistoryError(output) == null);
            Assert.Same(displayed, results.GetField(data));
            Assert.Equal(31, results.ComplexAngleDeg);
        }
        [Fact]
        public void ComplexFrequency_PreservesAnImaginaryPartAtSmallPhase()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            StepTypeEnum type = StepTypeEnum.ComplexFrequency;
            AddField(results, "DISP", new string[] { "U1", "U2", "U3" }, 1, 1e17f, type);
            AddField(results, "PDISP", new string[] { "MAG1", "MAG2", "MAG3", "PHA1", "PHA2", "PHA3" }, 1, 1e17f, type);
            Field polar = results.GetField(new FieldData("PDISP", null, 2, 1));
            Array.Fill(polar.GetComponentValues("PHA1"), 1e-15f);
            results.PrepareComplexResults();
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            Assert.Equal(100 * Math.PI / 180, Value(results, results.GetFieldData("DISP", "U1", 2, 1)), 5);
        }
        [Theory]
        [InlineData(ComplexResultTypeEnum.Phase, "F1", "ALL")]
        [InlineData(ComplexResultTypeEnum.Max, "ALL", "F1")]
        public void HistoryOptions_UseTheRequestedRepresentation(ComplexResultTypeEnum displayed, string visible, string hidden)
        {
            FeResults results = CreateForceResults();
            results.SetComplexResultTypeAndAngle(displayed, 33);
            Assert.Contains(visible, results.GetFieldComponentNames("FORC"));
            Assert.DoesNotContain(hidden, results.GetFieldComponentNames("FORC"));
            Assert.Contains(hidden, results.GetHistoryFieldComponents()["FORC"]);
            Assert.Contains(hidden, results.GetHistoryComponentNames("FORC", ComplexResultTypeEnum.Real));
            Assert.DoesNotContain(hidden, results.GetHistoryComponentNames("FORC", displayed));
            Assert.Equal(displayed, results.ComplexResultType);
        }
        [Theory]
        [InlineData(StepTypeEnum.ComplexFrequency, true)]
        [InlineData(StepTypeEnum.ComplexFrequency, false)]
        [InlineData(StepTypeEnum.SteadyStateDynamics, false)]
        public void AxisymmetricStress_ScalesBothPartsBeforeComputingPhase(StepTypeEnum type, bool withDisplacement)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            results.ModelSpace = "Axisymmetric";
            string[] stress = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            AddField(results, "STRESS", stress, 1, 3, type);
            AddField(results, "STRESSI", stress, 1, 4, type);
            if (withDisplacement)
            {
                string[] vector = new string[] { "U1", "U2", "U3" };
                AddField(results, "DISP", vector, 1, 3, type);
                AddField(results, "DISPI", vector, 1, 4, type);
            }
            results.PrepareComplexResults();
            FrdFileReader.ScaleAxisymmetricModesToRevolution(results);
            FieldData x = results.GetFieldData("STRESS", "S11", 2, 1);
            double scale = type == StepTypeEnum.ComplexFrequency ? 1 / Math.Sqrt(180) : 1;
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Magnitude, 0);
            Assert.Equal(5 * scale, Value(results, x), 5);
            results.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Phase, 0);
            Assert.Equal(53.130102, Value(results, x), 4);
            FeResults saved = RoundTrip(results, true);
            Assert.Equal(53.130102, Value(saved, x), 4);
            saved.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.RealAtAngle, 90);
            Assert.Equal(-4 * scale, Value(saved, x), 5);
            using TemporaryFolder folder = new TemporaryFolder();
            string path = folder.GetFileName("Mode.frd");
            FrdFileWriter.Write(path, saved);
            FeResults exported = FrdFileReader.Read(path);
            Assert.Equal(3, Value(exported, x), 5);
            exported.SetComplexResultTypeAndAngle(ComplexResultTypeEnum.Imaginary, 0);
            Assert.Equal(4, Value(exported, x), 5);
        }
        [Fact]
        public void LegacyHarmonicHistory_FlagsARealOnlySourceWithoutRemovingItsSamples()
        {
            FeResults results = CreateResults();
            // The old dialog allowed a static stress to be selected when a later step was harmonic.
            ResultHistoryOutputFromField output = new ResultHistoryOutputFromField("Legacy", null, RegionTypeEnum.Selection,
                                                                                   "STRESS", new string[] { "S11" });
            output.StepId = 1;
            output.StepIncrementId = 2;
            output.Harmonic = true;
            output.CreationIds = new int[] { 6 };
            results.AddResultHistoryOutput(output);
            Assert.False(output.Valid);
            output.Valid = true; // Simulate the flag in a project saved by the old reader.
            FeResults saved = RoundTrip(results);
            saved.UpdateResultEquations();
            Assert.False(saved.GetResultHistoryOutput("Legacy").Valid);
            string[] errors = saved.CheckValidity(new System.Collections.Generic.List<Tuple<NamedClass, string>>());
            Assert.Contains("History output: Legacy", errors);
            Assert.False(saved.GetResultHistoryOutput("Legacy").Valid);
            HistoryResultSet stored = saved.GetHistoryResultSet("Legacy");
            Assert.Equal(361, stored.Fields["STRESS"].Components["S11"].Entries["6"].Values.Count);
        }
        private static FeResults CreateFilteredResults(FieldResultFilterTypeEnum filter)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            results.Mesh.Elements[1] = new LinearTetraElement(1, new int[] { 1, 2, 3, 9 });
            results.Mesh.Elements.Add(2, new LinearTetraElement(2, new int[] { 1, 2, 3, 4 }));
            results.Mesh.Elements.Add(3, new LinearTetraElement(3, new int[] { 2, 3, 4, 5 }));
            foreach (string name in new string[] { "DISP", "DISPI" })
            {
                Field field = new Field(name);
                float[] values = name == "DISP" ? new float[] { 3, -3, 3, 0, 0, 0, 0, 1 } :
                                                  new float[] { 4, -4, 0, 0, 0, 0, 0, 2 };
                field.AddComponent("U1", values);
                field.AddComponent("U2", new float[values.Length]);
                field.AddComponent("U3", new float[values.Length]);
                field.ComputeInvariants();
                FieldData data = new FieldData(name, null, 2, 1);
                data.StepType = StepTypeEnum.SteadyStateDynamics;
                data.GlobalIncrementId = 3;
                data.Time = 10;
                results.AddField(data, field);
            }
            results.PrepareComplexResults();
            CoordinateSystem axes = new CoordinateSystem("Identity", false);
            results.Mesh.CoordinateSystems.Add(axes.Name, new PmxObjectSerializer().Clone(axes));
            var output = new ResultFieldOutputCoordinateSystemTransform("Filtered", "DISP", axes.Name);
            output.Filter1.Type = filter;
            results.AddResultFieldOutput(output);
            return results;
        }
        private static FeResults CreateMixedShellResults()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] stress = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            string[] strain = new string[] { "E11", "E22", "E33", "E12", "E23", "E13" };
            AddField(results, "STRESS", stress, 1, 12, StepTypeEnum.SteadyStateDynamics);
            AddField(results, "STRESSI", stress, 1, 5, StepTypeEnum.SteadyStateDynamics);
            AddField(results, "TOSTRAIN", strain, 1, 12, StepTypeEnum.SteadyStateDynamics);
            AddField(results, "TOSTRAII", strain, 1, 5, StepTypeEnum.SteadyStateDynamics);
            results.PrepareComplexResults();
            results.Mesh.Elements[1] = new LinearTetraElement(1, new int[] { 6, 2, 3, 9 });
            results.Mesh.Elements.Add(2, new LinearTetraElement(2, new int[] { 6, 3, 4, 9 }));
            ShellResultData shell = new ShellResultData();
            shell.Elements.Add(1, new ShellResultElement(1, "Plate", 1, "Ply", new double[] { 1, 0, 0 },
                                                         new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 }));
            shell.Elements.Add(2, new ShellResultElement(2, "Plate", 1, "Ply", new double[] { 0, 1, 0 },
                                                         new double[] { -1, 0, 0 }, new double[] { 0, 0, 1 }));
            results.ShellResultData = shell;
            results.AddResultFieldOutput(new ResultFieldOutputMaterialAxes("Local", "STRESS"));
            return results;
        }
        private static void AddTurnedField(FeResults results, string fieldName)
        {
            CoordinateSystem axes = new CoordinateSystem("Axes", false);
            axes.X2.SetEquationFromValue(0);
            axes.Y2.SetEquationFromValue(1);
            axes.X3.SetEquationFromValue(-1);
            axes.Y3.SetEquationFromValue(0);
            results.Mesh.CoordinateSystems.Add(axes.Name, new PmxObjectSerializer().Clone(axes));
            results.AddResultFieldOutput(new ResultFieldOutputCoordinateSystemTransform("Turned", fieldName, axes.Name));
        }
        private static FeResults RoundTrip(FeResults results, bool compressed = false)
        {
            FeResults restored = new PmxObjectSerializer().Clone(results);
            using MemoryStream stream = new MemoryStream();
            FeResults.WriteToFileStream(results, stream, compressed ? CompressionLevel.Fastest : CompressionLevel.NoCompression,
                                        compressed);
            stream.Position = 0;
            FeResults.ReadFromFileStream(restored, stream, 3_000_000, compressed);
            return restored;
        }
        private static double Value(FeResults results, FieldData data)
        {
            return results.GetValues(data, new int[] { 9 })[0];
        }
        private static FeResults CreateForceResults()
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] names = new string[] { "F1", "F2", "F3" };
            AddField(results, "FORC", names, 1, 3, StepTypeEnum.SteadyStateDynamics);
            AddField(results, "FORCI", names, 1, 4, StepTypeEnum.SteadyStateDynamics);
            results.PrepareComplexResults();
            return results;
        }
        private static FeResults CreateResults(StepTypeEnum type = StepTypeEnum.SteadyStateDynamics)
        {
            FeResults results = FrdFileReader.Read(TestFiles.GetFileName("Cube.frd"));
            string[] vector = new string[] { "U1", "U2", "U3" };
            string[] tensor = new string[] { "S11", "S22", "S33", "S12", "S23", "S13" };
            for (int increment = 1; increment <= 2; increment++)
            {
                AddField(results, "DISP", vector, increment, 3, type);
                AddField(results, "DISPI", vector, increment, 4, type);
                AddField(results, "STRESS", tensor, increment, 12, type);
                AddField(results, "STRESSI", tensor, increment, 5, type);
            }
            results.PrepareComplexResults();
            return results;
        }
        private static void AddField(FeResults results, string name, string[] components, int increment, float value,
                                     StepTypeEnum type, int step = 2)
        {
            Field field = new Field(name);
            foreach (string component in components)
            {
                float[] values = new float[results.Mesh.Nodes.Count];
                if (component == components[0]) Array.Fill(values, value * increment);
                field.AddComponent(component, values);
            }
            field.ComputeInvariants();
            FieldData data = new FieldData(name, null, step, increment);
            data.StepType = type;
            data.GlobalIncrementId = increment + 2 * (step - 1);
            data.Time = increment * 10;
            results.AddField(data, field);
        }
    }
}
