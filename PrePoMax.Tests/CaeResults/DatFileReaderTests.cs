// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using CaeResults;
using Xunit;

namespace PrePoMax.Tests
{
    public class DatFileReaderTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Fact]
        public void Read_NodeOutput_CollectsTheIncrements()
        {
            HistoryResults results = Read(false);
            HistoryResultEntries entries = GetEntries(results, "TOP", "DISPLACEMENTS", "U1", "6");
            //
            Assert.Equal(new double[] { 0.5, 1 }, entries.Time);
            Assert.Equal(new double[] { 0.003, 0.006 }, entries.Values);
            Assert.Equal(new double[] { -12.5 }, GetEntries(results, "BOTTOM", "FORCES", "RF1", "1").Values);
        }
        [Fact]
        public void Read_Stresses_NamesTheShearComponentsAndComputesMises()
        {
            HistoryResults results = Read(false);
            // The file lists sxz before syz
            Assert.Equal(new double[] { 7 }, GetEntries(results, "BODY", "STRESSES", "S13", "1_2").Values);
            Assert.Equal(new double[] { 9 }, GetEntries(results, "BODY", "STRESSES", "S23", "1_2").Values);
            Assert.Equal(100, GetEntries(results, "BODY", "STRESSES", "MISES", "1_1").Values[0], 9);
            Assert.Equal(Math.Sqrt(3 * (7 * 7 + 9 * 9)), GetEntries(results, "BODY", "STRESSES", "MISES", "1_2").Values[0], 9);
        }
        [Fact]
        public void Read_Axisymmetric_GivesTheForcesOfTheFullRevolution()
        {
            HistoryResults results = Read(true);
            // CalculiX writes the forces of a 2 degree segment
            Assert.Equal(180 * -12.5, GetEntries(results, "BOTTOM", "FORCES", "RF1", "1").Values[0], 9);
            Assert.Equal(0.003, GetEntries(results, "TOP", "DISPLACEMENTS", "U1", "6").Values[0], 9);
        }
        private static HistoryResults Read(bool axisymmetric)
        {
            string[] errors;
            HistoryResults results = DatFileReader.Read(TestFiles.GetFileName("Static.dat"), new string[0], axisymmetric, null,
                                                        out errors, out _);
            Assert.Empty(errors);
            return results;
        }
        private static HistoryResultEntries GetEntries(HistoryResults results, string setName, string fieldName,
                                                       string componentName, string entryName)
        {
            return results.Sets[setName].Fields[fieldName].Components[componentName].Entries[entryName];
        }
    }
}
