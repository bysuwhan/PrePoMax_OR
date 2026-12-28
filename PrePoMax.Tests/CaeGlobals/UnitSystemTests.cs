// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class UnitSystemTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData(UnitSystemType.M_KG_S_C, "m", "kg", "N", "Pa", "°C")]
        [InlineData(UnitSystemType.MM_TON_S_C, "mm", "t", "N", "MPa", "°C")]
        [InlineData(UnitSystemType.M_TON_S_C, "m", "t", "kN", "kPa", "°C")]
        [InlineData(UnitSystemType.UNIT_LESS, "", "", "", "", "")]
        public void Abbreviations_MatchTheUnitSystem(UnitSystemType type, string length, string mass, string force,
                                                     string pressure, string temperature)
        {
            UnitSystem unitSystem = new UnitSystem(type);
            //
            Assert.Equal(length, unitSystem.LengthUnitAbbreviation);
            Assert.Equal(mass, unitSystem.MassUnitAbbreviation);
            Assert.Equal(force, unitSystem.ForceUnitAbbreviation);
            Assert.Equal(pressure, unitSystem.PressureUnitAbbreviation);
            Assert.Equal(temperature, unitSystem.TemperatureUnitAbbreviation);
        }
        [Fact]
        public void EigenvalueUnit_IsSquared()
        {
            Assert.Equal("rad²/s²", new UnitSystem(UnitSystemType.MM_TON_S_C).EigenvalueUnitAbbreviation);
        }
        [Theory]
        [InlineData("25 mm", 0.025)]
        [InlineData("1 in", 0.0254)]
        [InlineData("3", 3)]
        [InlineData("=2*3 cm", 0.06)]
        [InlineData("2*3 cm", 0.06)]
        public void LengthConverter_ReadsAnyUnitIntoTheCurrentOne(string text, double meters)
        {
            new UnitSystem(UnitSystemType.M_KG_S_C);
            // A value without a unit is in the current unit
            Assert.Equal(meters, (double)new StringLengthConverter().ConvertFromString(text), 12);
        }
        [Theory]
        [InlineData(UnitSystemType.M_KG_S_C, 1)]
        [InlineData(UnitSystemType.MM_TON_S_C, 1E-3)]
        [InlineData(UnitSystemType.M_TON_S_C, 1E-3)]
        [InlineData(UnitSystemType.IN_LB_S_F, 0.0254 / 4.4482216152605 / 1.8 / 1.8 / 1.8 / 1.8)]
        public void StefanBoltzmannConstant_IsTheSameInAnyUnitSystem(UnitSystemType type, double factor)
        {
            UnitSystem unitSystem = new UnitSystem(type);
            double value = 5.670374419E-8 * factor;
            Assert.Equal(value, unitSystem.StefanBoltzmann, 1E-5 * value);
        }
        [Theory]
        [InlineData(0, "0")]
        [InlineData(7850, "7850")]
        [InlineData(210000, "210000")]
        [InlineData(999999.5, "999999.5")]
        [InlineData(1000000, "1E6")]
        [InlineData(50000000, "50E6")]
        [InlineData(-50000000, "-50E6")]
        [InlineData(1500000, "1.5E6")]
        [InlineData(1234567, "1234567")]
        [InlineData(1234567.89, "1234567.89")]
        [InlineData(210000000000, "210E9")]
        [InlineData(1.23456E17, "123.456E15")]
        [InlineData(1E100, "10E99")]
        [InlineData(0.00001, "1E-05")]
        [InlineData(double.PositiveInfinity, "Infinity")]
        public void EngineeringString_ShortensLargeNumbers(double value, string text)
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                Assert.Equal(text, value.ToEngineeringString());
                Assert.Equal(value, double.Parse(value.ToEngineeringString()));
            }
            finally { CultureInfo.CurrentCulture = culture; }
        }
        [Fact]
        public void Converters_ReadTheLargeNumbersTheyWrite()
        {
            int count = 0;
            // These do not write a single double value
            Type[] otherTypes = new Type[] { typeof(StringDoubleArrayConverter), typeof(StringLengthPixelConverter),
                                             typeof(StringStringDefaultConverter) };
            Type[] types = typeof(StringPressureConverter).Assembly.GetTypes();
            foreach (UnitSystemType unitSystemType in new UnitSystemType[] { UnitSystemType.M_KG_S_C, UnitSystemType.MM_TON_S_C,
                                                                             UnitSystemType.M_TON_S_C, UnitSystemType.IN_LB_S_F,
                                                                             UnitSystemType.UNIT_LESS })
            {
                new UnitSystem(unitSystemType);
                foreach (Type type in types)
                {
                    if (!type.Name.StartsWith("String") || type.Name.StartsWith("StringInteger") ||
                        otherTypes.Contains(type) || type.IsAbstract || type.IsGenericType ||
                        !typeof(TypeConverter).IsAssignableFrom(type) ||
                        type.GetConstructor(Type.EmptyTypes) == null) continue;
                    //
                    TypeConverter converter = (TypeConverter)Activator.CreateInstance(type);
                    string plain = converter.ConvertTo(2500.0, typeof(string)) as string;
                    if (plain == null || !plain.StartsWith("2500")) continue;
                    //
                    string text = (string)converter.ConvertTo(250000000.0, typeof(string));
                    Assert.True(text == "250E6" + plain.Substring(4), type.Name + ": " + text);
                    Assert.True(Math.Abs((double)converter.ConvertFrom(text) - 250000000) < 1E-3, type.Name + ": " + text);
                    count++;
                }
            }
            Assert.True(count > 200, count.ToString());
        }
        [Fact]
        public void EquationContainer_KeepsEquationsAndShortensValues()
        {
            new UnitSystem(UnitSystemType.MM_TON_S_C);
            EquationContainer container = new EquationContainer(typeof(StringPressureConverter), 50000000);
            Assert.Equal("50E6 MPa", container.Equation.Equation);
            Assert.Equal(50000000, container.Value);
            //
            container.SetEquation("=50000000*2");
            Assert.Equal("=50000000*2", container.Equation.Equation);
            Assert.Equal(100000000, container.Value);
            //
            container.SetEquation("=50E6*2");
            Assert.Equal(100000000, container.Value);
        }
        [Fact]
        public void Converters_FollowTheUnitSystemSetLast()
        {
            new UnitSystem(UnitSystemType.MM_TON_S_C);
            Assert.Equal(1000, (double)new StringLengthConverter().ConvertFromString("1 m"), 9);
            Assert.Equal(1, (double)new StringPressureConverter().ConvertFromString("1000000 Pa"), 9);
            Assert.Equal("5 mm", new StringLengthConverter().ConvertToString(5.0));
            //
            new UnitSystem(UnitSystemType.IN_LB_S_F);
            Assert.Equal(1, (double)new StringLengthConverter().ConvertFromString("25.4 mm"), 9);
            Assert.Equal(145.037737730, (double)new StringPressureConverter().ConvertFromString("1 MPa"), 6);
            Assert.Equal(212, (double)new StringTemperatureConverter().ConvertFromString("100 °C"), 9);
            //
            new UnitSystem(UnitSystemType.UNIT_LESS);
            Assert.Equal("5", new StringLengthConverter().ConvertToString(5.0));
        }
        [Fact]
        public void Converter_WrongUnit_ListsTheSupportedOnes()
        {
            Exception exception = Assert.ThrowsAny<Exception>(() => new StringLengthConverter().ConvertFromString("5 kg"));
            Assert.Contains("Supported length abbreviations", exception.Message);
            Assert.Contains("mm", exception.Message);
        }
        [Fact]
        public void Converter_WritesFifteenDigits()
        {
            new UnitSystem(UnitSystemType.MM_TON_S_C);
            Assert.Equal("0.3 mm", new StringLengthConverter().ConvertToString(0.1 + 0.2));
        }
        [Fact]
        public void AngleDegConverter_IsInDegreesInEveryUnitSystem()
        {
            new UnitSystem(UnitSystemType.MM_TON_S_C);
            Assert.Equal(180, (double)new StringAngleDegConverter().ConvertFromString("=pi rad"), 9);
            Assert.Equal("90 °", new StringAngleDegConverter().ConvertToString(90.0));
        }
        [Fact]
        public void FixedConverter_StoresFixedAsInfinity()
        {
            StringLengthFixedDOFConverter converter = new StringLengthFixedDOFConverter();
            //
            Assert.Equal(double.PositiveInfinity, converter.ConvertFromString("Fixed"));
            Assert.Equal("Fixed", converter.ConvertToString(double.PositiveInfinity));
            Assert.Equal(0.0, converter.ConvertFromString("0"));
        }
        [Fact]
        public void IntegerDefaultConverter_RoundsAndKeepsDefault()
        {
            StringIntegerDefaultConverter converter = new StringIntegerDefaultConverter();
            //
            Assert.Equal(int.MinValue, converter.ConvertFromString("Default"));
            Assert.Equal("Default", converter.ConvertToString(int.MinValue));
            Assert.Equal(3, converter.ConvertFromString("2.5"));
            Assert.Equal(-3, converter.ConvertFromString("=-5/2"));
            Assert.ThrowsAny<Exception>(() => converter.ConvertFromString("5 mm"));
        }
        [Fact]
        public void PutInForce_NestedScopes_RestoreTheOuterUnits()
        {
            UnitSystem inches = new UnitSystem(UnitSystemType.IN_LB_S_F);
            UnitSystem millimeters = new UnitSystem(UnitSystemType.MM_TON_S_C);
            new UnitSystem(UnitSystemType.M_KG_S_C);
            //
            Assert.Equal("m", StringLengthConverter.GetUnitAbbreviation());
            using (millimeters.PutInForce())
            {
                Assert.Equal("mm", StringLengthConverter.GetUnitAbbreviation());
                using (inches.PutInForce()) Assert.Equal("in", StringLengthConverter.GetUnitAbbreviation());
                Assert.Equal("mm", StringLengthConverter.GetUnitAbbreviation());
                // The scope wins over a unit system that is set meanwhile
                new UnitSystem(UnitSystemType.M_TON_S_C);
                Assert.Equal("mm", StringLengthConverter.GetUnitAbbreviation());
            }
            Assert.Equal("m", StringLengthConverter.GetUnitAbbreviation());
        }
        [Theory]
        [InlineData(typeof(StringLengthConverter), 25.4, 1)]
        [InlineData(typeof(StringForceConverter), 4.4482216152605, 1)]
        [InlineData(typeof(StringEnergyConverter), 112.984829027617, 1)]
        [InlineData(typeof(StringTemperatureConverter), 0, 32)]
        public void Convert_FromMillimetersToInches(Type converterType, double value, double expected)
        {
            TypeConverter converter = (TypeConverter)Activator.CreateInstance(converterType);
            UnitSystem millimeters = new UnitSystem(UnitSystemType.MM_TON_S_C);
            UnitSystem inches = new UnitSystem(UnitSystemType.IN_LB_S_F);
            //
            Assert.Equal(expected, millimeters.Convert(value, converter, inches), 5);
        }
        [Fact]
        public void Convert_DensityOfSteel()
        {
            UnitSystem millimeters = new UnitSystem(UnitSystemType.MM_TON_S_C);
            UnitSystem meters = new UnitSystem(UnitSystemType.M_KG_S_C);
            Assert.Equal(7850, millimeters.Convert(7.85E-9, new StringDensityConverter(), meters), 6);
        }
        [Theory]
        [InlineData(UnitSystemType.M_KG_S_C, -273.15, 5.67038E-8, 6.6743E-11)]
        [InlineData(UnitSystemType.MM_TON_S_C, -273.15, 5.67038E-11, 66.743)]
        [InlineData(UnitSystemType.UNIT_LESS, 0, 0, 0)]
        public void Constants_AreInTheUnitsInForce(UnitSystemType type, double absoluteZero, double stefanBoltzmann,
                                                   double newtonGravity)
        {
            UnitSystem unitSystem = new UnitSystem(type);
            //
            Assert.Equal(absoluteZero, unitSystem.AbsoluteZero, 6);
            Assert.Equal(stefanBoltzmann, unitSystem.StefanBoltzmann, 1E-6 * stefanBoltzmann);
            Assert.Equal(newtonGravity, unitSystem.NewtonGravity, 1E-6 * newtonGravity);
        }
    }
}
