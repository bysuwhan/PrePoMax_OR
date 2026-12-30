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
using System.Linq;
using CaeGlobals;
using CaeMesh;
using CaeModel;
using CaeResults;
using FileInOut.Input;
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
        public void Read_HarmonicResponse_SeparatesFrequenciesThatPrintTheSameInTheNodalOutput()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("NarrowSweep.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string nodal = " displacements (vx,vy,vz) for set TOP and time  0.1604161E+03";
            File.WriteAllLines(fileName, new string[]
            {
                " S T E P       2", "",
                header + "0.1604161100000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                nodal, "", "    6   3  0  0", "", nodal, "", "    6   4  0  0", "",
                header + "0.1604161175000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                nodal, "", "    6  -5  0  0", "", nodal, "", "    6  12  0  0", "",
                " S T E P       3", "", nodal, "", "    6  42  0  0", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            HistoryResultEntries magnitudes = GetEntries(results, "TOP", "DISPLACEMENTS_MAG", "U1", "6");
            Assert.Equal(new double[] { 160.41611, 160.4161175 }, magnitudes.Time);
            Assert.Equal(new double[] { 5, 13 }, magnitudes.Values);
            Assert.Equal(new double[] { 3, -5 }, GetEntries(results, "TOP", "DISPLACEMENTS_RE", "U1", "6").Values);
            Assert.Equal(new double[] { 4, 12 }, GetEntries(results, "TOP", "DISPLACEMENTS_IM", "U1", "6").Values);
            Assert.Equal(new double[] { 160.4161 }, GetEntries(results, "TOP", "DISPLACEMENTS", "U1", "6").Time);
        }
        [Fact]
        public void Read_HarmonicResponse_PairsOnlyRowsFromTheSameSampleAcrossRepeatedSweeps()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Incomplete.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string nodal = " displacements (vx,vy,vz) for set TOP and time  0.1000000E+03";
            File.WriteAllLines(fileName, new string[]
            {
                " S T E P       2", "",
                header + "0.1000000000000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                nodal, "", "    6   3  0  0", "    7   5  0  0", "    8   6  0  0", "", nodal, "", "    7  12  0  0", "",
                " S T E P       3", "",
                nodal, "", "    7   8  0  0", "", nodal, "", "    6   4  0  0", "    7  15  0  0", "    8   8  0  0", "",
                " S T E P       4", "",
                nodal, "", "    6  -7  0  0", "    7   9  0  0", "", nodal, "", "    7  40  0  0", "    6  24  0  0", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            HistoryResultEntries magnitudes = GetEntries(results, "TOP", "DISPLACEMENTS_MAG", "U1", "6");
            Assert.Equal(new double[] { 25 }, magnitudes.Values);
            Assert.Equal(new double[] { 100 }, magnitudes.Time);
            HistoryResultEntries phase = GetEntries(results, "TOP", "DISPLACEMENTS_PHA", "U1", "6");
            Assert.Equal(magnitudes.Time, phase.Time);
            Assert.Equal(Math.Atan2(24, -7) * 180 / Math.PI, Assert.Single(phase.Values), 11);
            Assert.Equal(new double[] { 13, 17, 41 }, GetEntries(results, "TOP", "DISPLACEMENTS_MAG", "U1", "7").Values);
            Assert.Equal(new double[] { 3, -7 }, GetEntries(results, "TOP", "DISPLACEMENTS_RE", "U1", "6").Values);
            Assert.Equal(new double[] { 4, 24 }, GetEntries(results, "TOP", "DISPLACEMENTS_IM", "U1", "6").Values);
            Assert.False(results.Sets["TOP"].Fields["DISPLACEMENTS_MAG"].Components["U1"].Entries.ContainsKey("8"));
            Assert.Contains("TOP", Assert.Single(errors));
        }
        [Theory]
        [InlineData("stresses", "STRESSES", "s", "    1  1  3  0  0  0  0")]
        [InlineData("strains", "STRAINS", "e", "    1  1  3  0  0  0  0  ********")]
        [InlineData("mechanical strains", "MECHANICAL_STRAINS", "e", "    1  1  3  0  0  0  0  0  4")]
        [InlineData("stresses", "STRESSES", "s", "    1")]
        [InlineData("stresses", "STRESSES", "s", "    *  1  3  0  0  0  0  0")]
        public void Read_IncompleteTensor_DoesNotShiftTheNextHarmonicSample(string title, string name, string prefix, string row)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("IncompleteTensor.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string components = "pxx,pyy,pzz,pxy,pxz,pyz".Replace("p", prefix);
            string block = " " + title + " (elem, integ.pnt.," + components + ") for set BODY and time  0.1000000E+03";
            File.WriteAllLines(fileName, new string[]
            {
                " S T E P       2", "",
                header + "0.1000000000000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                block, "", row, "    2  1  5  0  0  0  0  0  L", "",
                block, "", "    1  1  4  0  0  0  0  0", "    2  1  12  0  0  0  0  0  L", "",
                " S T E P       3", "",
                block, "", "    1  1  6  0  0  0  0  0", "",
                block, "", "    1  1  8  0  0  0  0  0", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Contains(errors, error => error.Contains("BODY") && error.Contains("tensor"));
            string component = prefix.ToUpperInvariant() + "11";
            Assert.Equal(new double[] { 4, 8 }, GetEntries(results, "BODY", name + "_IM", component, "1_1").Values);
            Assert.Equal(new double[] { 6 }, GetEntries(results, "BODY", name + "_RE", component, "1_1").Values);
            Assert.Equal(new double[] { 10 }, GetEntries(results, "BODY", name + "_MAG", component, "1_1").Values);
            Assert.Equal(new double[] { 13 }, GetEntries(results, "BODY", name + "_MAG", component, "2_1").Values);
            Assert.True(GetEntries(results, "BODY", name + "_RE", component, "2_1").Local);
            Assert.Equal(6, Assert.Single(GetEntries(results, "BODY", name + "_RE", "TRESCA", "1_1").Values), 10);
        }
        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(15)]
        [InlineData(16)]
        [InlineData(17)]
        [InlineData(30)]
        [InlineData(31)]
        public void Read_ComplexFrequency_KeepsEachBaseModeAndTheFollowingTurningDirections(int modes)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Spin.dat");
            using (StreamWriter writer = new StreamWriter(fileName))
            {
                writer.WriteLine(" S T E P       3\n");
                writer.WriteLine(" E I G E N V A L U E   O U T P U T\n");
                writer.WriteLine(" MODE NO    FREQUENCY\n REAL PART   IMAGINARY PART\n (RAD/TIME)   (CYCLES/TIME)   (RAD/TIME)\n");
                for (int i = 1; i <= modes; i++) writer.WriteLine(i + "  123  19.58  0");
                writer.WriteLine("\n Modal Assurance Criterium\n");
                for (int row = 1; row <= 2; row++)
                {
                    for (int i = 1; i <= modes; i++)
                    {
                        writer.Write("  " + (100 * row + i) + "E-03");
                        if (i % 15 == 0 || i == modes) writer.WriteLine();
                    }
                }
                writer.WriteLine("\n E I G E N M O D E   T U R N I N G   D I R E C T I O N\n");
                writer.WriteLine(" Axis reference direction:  0  0  1\n");
                writer.WriteLine(" MODE NO     TURNING DIRECTION (F=FORWARD,B=BACKWARD)\n");
                for (int i = 1; i <= modes; i++) writer.WriteLine(i + (i % 2 == 1 ? " F" : " B"));
            }
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            for (int i = 1; i <= modes; i++)
            {
                HistoryResultEntries column = GetEntries(results, "STEP_3", "FACTOR", "MODAL_ASSURANCE_CRITERIUM", "MODE_" + i);
                Assert.Equal(new double[] { 1, 2 }, column.Time);
                Assert.Equal(new double[] { (100 + i) / 1000.0, (200 + i) / 1000.0 }, column.Values);
            }
            Assert.Equal(new double[] { 1 }, GetEntries(results, "STEP_3", "ROTATION", "AXIS_DIRECTION", "Z").Values);
            HistoryResultEntries directions = GetEntries(results, "STEP_3", "ROTATION", "TURNING_DIRECTION", "DIRECTION");
            Assert.Equal(Enumerable.Range(1, modes).Select(i => i % 2 == 1 ? 1.0 : -1.0), directions.Values);
        }
        [Fact]
        public void Read_ComplexDisplacements_ReportsDuplicatesWithoutCountingThemAsAnotherSweep()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Duplicate.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string nodal = " displacements (vx,vy,vz) for set TOP and time  0.1000000E+03";
            File.WriteAllLines(fileName, new string[]
            {
                " S T E P       2", "",
                header + "0.1000000000000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                nodal, "", "    7   3  0  0", "", nodal, "", "    7  4  0  0", "",
                " S T E P       3", "",
                nodal, "", "    6   3  0  0", "    6  42  0  0", "", nodal, "", "    6  4  0  0", "",
                " S T E P       4", "",
                nodal, "", "    7   8  0  0", "", nodal, "", "    7  15  0  0", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Equal(new double[] { 3 }, GetEntries(results, "TOP", "DISPLACEMENTS_RE", "U1", "6").Values);
            Assert.Equal(new double[] { 5 }, GetEntries(results, "TOP", "DISPLACEMENTS_MAG", "U1", "6").Values);
            Assert.Equal(new double[] { 5, 17 }, GetEntries(results, "TOP", "DISPLACEMENTS_MAG", "U1", "7").Values);
            Assert.Contains(errors, error => error.Contains("TOP") && error.Contains("duplicate"));
        }
        [Fact]
        public void Read_ComplexContact_AggregatesEachFaceWithinEachSweepBeforeComputingMagnitude()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("ContactSweeps.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string face = " (slave element+face,";
            string end = ") for all contact elements and time  0.1000000E+03";
            string stress = " contact stress" + face + "press,tang1,tang2" + end;
            string energy = " contact spring energy" + face + "energy" + end;
            File.WriteAllLines(fileName, new string[]
            {
                " S T E P       2", "",
                header + "0.1000000000000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                stress, "", " 12  4  1  0  0", " 12  4  5  0  0", "", energy, "", " 12  4  1", " 12  4  2", "",
                stress, "", " 12  4  6  0  0", " 12  4  2  0  0", "", energy, "", " 12  4  3", " 12  4  1", "",
                " S T E P       3", "",
                stress, "", " 12  4  5  0  0", "", energy, "", " 12  4  5", "",
                stress, "", " 12  4 12  0  0", "", energy, "", " 12  4 12", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            const string set = "ALL_CONTACT_ELEMENTS";
            Assert.Equal(new double[] { 3, 5 }, GetEntries(results, set, "CONTACT_STRESS_RE", "PRESS", "12_4").Values);
            Assert.Equal(new double[] { 5, 13 }, GetEntries(results, set, "CONTACT_STRESS_MAG", "PRESS", "12_4").Values);
            Assert.Equal(new double[] { 5, 13 }, GetEntries(results, set, "CONTACT_SPRING_ENERGY_MAG", "ENERGY", "12_4").Values);
        }
        [Theory]
        [InlineData("displacements", "vx,vy,vz", "U", "    6   3  4  5  6")]
        [InlineData("displacements", "vx,vy,vz", "U", "    6   3  4")]
        [InlineData("velocities", "vx,vy,vz", "V", "    6   3  ********  5")]
        [InlineData("forces", "fx,fy,fz", "RF", "    *   3  4  5")]
        public void Read_ComplexNodalVector_RejectsMalformedRowsWithoutShiftingLaterSamples(string title, string components,
                                                                                          string prefix, string row)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("IncompleteVector.dat");
            string header = "P A R T I C I P A T I O N   F A C T O R S   F O R   F R E Q U E N C Y    ";
            string nodal = " " + title + " (" + components + ") for set TOP and time  0.1000000E+03";
            File.WriteAllLines(fileName, new string[]
            {
                " S T E P       2", "",
                header + "0.1000000000000E+03 (CYCLES/TIME)", "",
                " MODE NO    FREQUENCY               FACTOR", " (CYCLES/TIME)      REAL        IMAGINARY", "",
                "      1   0.2008322E+03   0.1615731E-02   0.5712478E-03", "",
                nodal, "", row, "    7   3  0  0", "", nodal, "", "    6  4  0  0", "    7  4  0  0", "",
                " S T E P       3", "",
                nodal, "", "    6   5  0  0", "", nodal, "", "    6  12  0  0", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            string field = title.ToUpperInvariant();
            Assert.Contains(errors, error => error.Contains("TOP") && error.Contains("vector"));
            Assert.Equal(new double[] { 5 }, GetEntries(results, "TOP", field + "_RE", prefix + "1", "6").Values);
            Assert.Equal(new double[] { 13 }, GetEntries(results, "TOP", field + "_MAG", prefix + "1", "6").Values);
            Assert.Equal(new double[] { 5 }, GetEntries(results, "TOP", field + "_MAG", prefix + "1", "7").Values);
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
        [Theory]
        [InlineData("stresses", "STRESSES", "s")]
        [InlineData("strains", "STRAINS", "e")]
        [InlineData("mechanical strains", "MECHANICAL_STRAINS", "e")]
        public void Read_PrincipalValuesPreserveTheHydrostaticPart(string title, string fieldName, string prefix)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Hydrostatic.dat");
            string components = "pxx,pyy,pzz,pxy,pxz,pyz".Replace("p", prefix);
            File.WriteAllLines(fileName, new string[]
            {
                "", " " + title + " (elem, integ.pnt.," + components + ") for set BODY and time  0.1000000E+01", "",
                "         1   1  3.000000E-01  3.000000E-01  3.000000E-01  0.000000E+00  0.000000E+00  0.000000E+00",
                "         1   2  3.000000E-01  3.000000E-01  3.000000E-01  1.000000E-06  0.000000E+00  0.000000E+00", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            //
            for (int i = 1; i <= 2; i++)
            {
                string entry = "1_" + i;
                double shear = i == 1 ? 0 : 1E-6;
                Assert.Equal(0.3 + shear, GetEntries(results, "BODY", fieldName, "PRINCIPAL_MAX", entry).Values[0], 12);
                Assert.Equal(0.3, GetEntries(results, "BODY", fieldName, "PRINCIPAL_MID", entry).Values[0], 12);
                Assert.Equal(0.3 - shear, GetEntries(results, "BODY", fieldName, "PRINCIPAL_MIN", entry).Values[0], 12);
                Assert.Equal(2 * shear, GetEntries(results, "BODY", fieldName, "TRESCA", entry).Values[0], 12);
            }
        }
        [Fact]
        public void Read_Stresses_PreservesThePrincipalRangeAndSignedMaximumInDoublePrecision()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Combined.dat");
            File.WriteAllLines(fileName, new string[]
            {
                "", " stresses (elem, integ.pnt.,sxx,syy,szz,sxy,sxz,syz) for set BODY and time  0.1000000E+01", "",
                "         1   1  1.000000E+16  1.000000E+16  1.000000E+16  1.000000E+00  0.000000E+00  0.000000E+00",
                "         1   2  3.000000E-01  3.000000E-01  3.000000E-01  1.000000E-06  0.000000E+00  0.000000E+00", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            Assert.Equal(2, GetEntries(results, "BODY", "STRESSES", "TRESCA", "1_1").Values[0], 12);
            Assert.Equal(0.300001, GetEntries(results, "BODY", "STRESSES", "SGN_MAX_ABS_PRI", "1_2").Values[0], 12);
        }
        [Theory]
        [InlineData("1.000000E-200", 1E-200)]
        [InlineData("1.000000E+200", 1E200)]
        public void Read_StressAndStrainInvariants_StayFiniteOutsideTheRangeOfSquaredValues(string text, double scale)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Shear.dat");
            string row = "         1   1  0.000000E+00  0.000000E+00  0.000000E+00  " + text + "  0.000000E+00  0.000000E+00";
            File.WriteAllLines(fileName, new string[]
            {
                "", " stresses (elem, integ.pnt.,sxx,syy,szz,sxy,sxz,syz) for set BODY and time  0.1000000E+01", "", row,
                "", " strains (elem, integ.pnt.,exx,eyy,ezz,exy,exz,eyz) for set BODY and time  0.1000000E+01", "", row, ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            foreach (string field in new string[] { "STRESSES", "STRAINS" })
            {
                double equivalent = Math.Sqrt(3) * (field == "STRESSES" ? 1 : 2.0 / 3);
                Assert.Equal(1, GetEntries(results, "BODY", field, "PRINCIPAL_MAX", "1_1").Values[0] / scale, 12);
                Assert.Equal(-1, GetEntries(results, "BODY", field, "PRINCIPAL_MIN", "1_1").Values[0] / scale, 12);
                Assert.Equal(2, GetEntries(results, "BODY", field, "TRESCA", "1_1").Values[0] / scale, 12);
                Assert.Equal(equivalent, GetEntries(results, "BODY", field, "MISES", "1_1").Values[0] / scale, 12);
            }
        }
        [Fact]
        public void Read_Stresses_SeparatesTwoClosePrincipalValuesAfterRotation()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Rotated.dat");
            // Outer products of (1, 2, 2) and (2, 1, -2) with weights 1 and 1E-9. Both have squared length 9.
            File.WriteAllLines(fileName, new string[]
            {
                "", " stresses (elem, integ.pnt.,sxx,syy,szz,sxy,sxz,syz) for set BODY and time  0.1000000E+01", "",
                "         1   1  1.000000004  4.000000001  4.000000004  2.000000002  1.999999996  3.999999998", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            Assert.Equal(9, GetEntries(results, "BODY", "STRESSES", "PRINCIPAL_MAX", "1_1").Values[0], 12);
            Assert.Equal(9E-9, GetEntries(results, "BODY", "STRESSES", "PRINCIPAL_MID", "1_1").Values[0], 12);
            Assert.Equal(0, GetEntries(results, "BODY", "STRESSES", "PRINCIPAL_MIN", "1_1").Values[0], 12);
        }
        [Theory]
        [InlineData("strains", "STRAINS")]
        [InlineData("mechanical strains", "MECHANICAL_STRAINS")]
        public void Read_Strains_ComputesTheEquivalentStrainOfTheField(string title, string fieldName)
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Strains.dat");
            File.WriteAllLines(fileName, new string[]
            {
                "", " " + title + " (elem, integ.pnt.,exx,eyy,ezz,exy,exz,eyz) for set BODY and time  0.1000000E+01", "",
                "         1   1  2.000000E-03 -1.000000E-03 -1.000000E-03  0.000000E+00  0.000000E+00  0.000000E+00",
                "         1   2  1.000000E-03  4.000000E-04 -7.000000E-04  3.000000E-04 -2.000000E-04  5.000000E-04", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            Field field = new Field(FOFieldNames.ToStrain);
            field.AddComponent(FOComponentNames.E11, new float[] { 2E-3f, 1E-3f });
            field.AddComponent(FOComponentNames.E22, new float[] { -1E-3f, 4E-4f });
            field.AddComponent(FOComponentNames.E33, new float[] { -1E-3f, -7E-4f });
            field.AddComponent(FOComponentNames.E12, new float[] { 0, 3E-4f });
            field.AddComponent(FOComponentNames.E23, new float[] { 0, 5E-4f });
            field.AddComponent(FOComponentNames.E13, new float[] { 0, -2E-4f });
            field.ComputeInvariants();
            float[] equivalent = field.GetComponentValues(FOComponentNames.Equivalent);
            // A strain without a change of volume has the equivalent strain of its axial component
            Assert.Equal(2E-3, GetEntries(results, "BODY", fieldName, "MISES", "1_1").Values[0], 12);
            Assert.Equal(equivalent[0], GetEntries(results, "BODY", fieldName, "MISES", "1_1").Values[0], 9);
            Assert.Equal(equivalent[1], GetEntries(results, "BODY", fieldName, "MISES", "1_2").Values[0], 9);
        }
        [Fact]
        public void Read_Axisymmetric_GivesTheForcesOfTheFullRevolution()
        {
            HistoryResults results = Read(true);
            // CalculiX writes the forces of a 2 degree segment
            Assert.Equal(180 * -12.5, GetEntries(results, "BOTTOM", "FORCES", "RF1", "1").Values[0], 9);
            Assert.Equal(0.003, GetEntries(results, "TOP", "DISPLACEMENTS", "U1", "6").Values[0], 9);
        }
        [Theory]
        [InlineData("CPS4", 2)]
        [InlineData("CPE4", 2)]
        [InlineData("CPS4R", 1)]
        public void Read_SectionPrintOfPlaneModel_GivesTheForcesOfTheWholeThickness(string elementType, double factor)
        {
            HistoryResults results = ReadPlaneSectionPrint(elementType, factor == 2, true, out string[] messages);
            Func<string, string, double> getValue = (field, component) => GetSectionValue(results, field, component);
            Assert.Empty(messages);
            Assert.Equal(factor * 1250, getValue("TOTAL_SURFACE_FORCE", "FX"), 9);
            Assert.Equal(factor * 12.5, getValue("SURFACE_AREA", "A"), 9);
            Assert.Equal(factor * -6250, getValue("MOMENT_ABOUT_ORIGIN", "MZ"), 9);
            Assert.Equal(factor == 1 ? 7 : 0, getValue("MOMENT_ABOUT_ORIGIN", "MX"), 9);
            Assert.Equal(factor * 5, getValue("SURFACE_LOADS", "BENDING_MOMENT"), 9);
            Assert.Equal(factor == 1 ? 0 : 5, getValue("CENTER_OF_GRAVITY_CG", "Y"), 9);
            Assert.Equal(0, getValue("CENTER_OF_GRAVITY_CG", "Z"), 9);
        }
        [Theory]
        [InlineData("CPS4", true, false, 1)]
        [InlineData("CPS4R", true, true, 1)]
        [InlineData("CPS4", false, true, 0)]
        [InlineData("CPS4", false, false, 0)]
        public void Read_SectionPrintOfPlaneModel_IsLeftAsWrittenWhenTheModelDoesNotFit(string elementType, bool halfThickness,
                                                                                        bool withModel, int messageCount)
        {
            HistoryResults results = ReadPlaneSectionPrint(elementType, halfThickness, withModel, out string[] messages);
            Assert.Equal(messageCount, messages.Length);
            Assert.Equal(1250, GetSectionValue(results, "TOTAL_SURFACE_FORCE", "FX"), 9);
        }
        private static double GetSectionValue(HistoryResults results, string fieldName, string componentName)
        {
            return results.Sets["RIGHT"].Fields[fieldName].Components[componentName].Entries.Values.Single().Values[0];
        }
        private static HistoryResults ReadPlaneSectionPrint(string elementType, bool halfThickness, bool withModel,
                                                            out string[] messages)
        {
            using UnattendedMessageBoxes messageBoxes = new UnattendedMessageBoxes();
            using TemporaryFolder folder = new TemporaryFolder();
            string inpFileName = folder.GetFileName("Plane.inp");
            File.WriteAllLines(inpFileName, new string[]
            {
                "*Node", "1, 0, 0", "2, 10, 0", "3, 10, 10", "4, 0, 10",
                "*Element, Type=" + elementType + ", Elset=Plate", "1, 1, 2, 3, 4",
                "*Elset, Elset=Right_S2", "1",
                "*Surface, Name=Right, Type=Element", "Right_S2, S2"
            });
            FeModel model = new FeModel("Model", new UnitSystem(UnitSystemType.MM_TON_S_C), true);
            model.Properties.ModelSpace = elementType.StartsWith("CPS") ? ModelSpaceEnum.PlaneStress :
                                                                          ModelSpaceEnum.PlaneStrain;
            InpFileReader.Read(inpFileName, ElementsToImport.All, model, null, out _);
            string datFileName = folder.GetFileName("Plane.dat");
            File.WriteAllLines(datFileName, new string[]
            {
                "", " statistics for surface set RIGHT and time  0.1000000E+01", "",
                "   total surface force (fx,fy,fz) and moment about the origin(mx,my,mz)", "",
                "    1.250000E+03  1.000000E+01  0.000000E+00  7.000000E+00 -9.020737E+02 -6.250000E+03", "",
                "   center of gravity and mean normal", "",
                (halfThickness ? "    1.000000E+01  5.000000E+00 -7.216878E-01" :
                                 "    1.110223E-16 -1.387779E-17  1.734723E-17") + "  1.000000E+00  0.000000E+00  0.000000E+00", "",
                "   moment about the center of gravity(mx,my,mz)", "",
                "    3.000000E+00  0.000000E+00  5.000000E+00", "",
                "   area, normal force (+ = tension), shear force (size), torque and bending moment (size)", "",
                "    1.250000E+01  1.250000E+03  1.000000E+01  3.000000E+00  5.000000E+00", ""
            });
            HistoryResults results = DatFileReader.Read(datFileName, new string[0], false, true, withModel ? model.Mesh : null,
                                                        out string[] errors, out messages);
            Assert.Empty(errors);
            return results;
        }
        [Fact]
        public void Read_TotalContactSpringEnergy()
        {
            using TemporaryFolder folder = new TemporaryFolder();
            string fileName = folder.GetFileName("Contact.dat");
            File.WriteAllLines(fileName, new string[]
            {
                "", " contact spring energy (slave element+face,energy) for all contact elements and time  0.1000000E+01", "",
                " total contact spring energy for time  0.1000000E+01", "", "        2.000000E-01", "",
                " total contact spring energy for time  0.1000000E+01", "", "        2.000000E-01", "",
                " total number of contact elements for time  0.1000000E+01", "", "              112", ""
            });
            HistoryResults results = DatFileReader.Read(fileName, new string[0], false, false, null, out string[] errors, out _);
            Assert.Empty(errors);
            HistoryResultSet set = results.Sets["ALL_CONTACT_ELEMENTS"];
            HistoryResultEntries energy = set.Fields["TOTAL_CONTACT_SPRING_ENERGY"].Components["ENERGY"].Entries.Values.Single();
            Assert.Equal(new double[] { 0.2 }, energy.Values);
            Assert.True(set.Fields.ContainsKey("TOTAL_NUMBER_OF_CONTACT_ELEMENTS"));
        }
        private static HistoryResults Read(bool axisymmetric)
        {
            string[] errors;
            HistoryResults results = DatFileReader.Read(TestFiles.GetFileName("Static.dat"), new string[0], axisymmetric, false,
                                                        null, out errors, out _);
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
