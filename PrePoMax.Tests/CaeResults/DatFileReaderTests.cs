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
