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
using Xunit;

namespace PrePoMax.Tests
{
    public class MyNCalcTests : StaticStateTest
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData("", 0)]
        [InlineData("   ", 0)]
        [InlineData("=", 0)]
        [InlineData(" 5.5 ", 5.5)]
        [InlineData("-1E-3", -0.001)]
        [InlineData("=2+3*4", 14)]
        [InlineData("=(2+3)*4", 20)]
        [InlineData("=7%4", 3)]
        [InlineData("=2^10", 1024)]
        [InlineData("=2**3", 8)]
        [InlineData("=2^-1", 0.5)]
        [InlineData("=10^-3^2", 1E-9)]
        [InlineData("=sqrt(16)+ABS(-2)", 6)]
        [InlineData("=if(1<2, 10, 20)", 10)]
        [InlineData("=1=2", 0)]
        public void SolveEquation_ReturnsValue(string equation, double expected)
        {
            Assert.Equal(expected, MyNCalc.SolveEquation(equation), 12);
        }
        [Fact]
        public void SolveEquation_WholeNumbers_AreNotIntegers()
        {
            Assert.Equal(4.2E9, MyNCalc.SolveEquation("=210000*20000"));
            Assert.Equal(0.5, MyNCalc.SolveEquation("=1/2"));
        }
        [Fact]
        public void SolveEquation_NegativeZero_IsZero()
        {
            Assert.False(double.IsNegative(MyNCalc.SolveEquation("=-0*1")));
        }
        [Fact]
        public void SolveEquation_WithoutEqualSign_Throws()
        {
            CaeException exception = Assert.Throws<CaeException>(() => MyNCalc.SolveEquation("2+3"));
            Assert.Contains("must start with =", exception.Message);
        }
        [Theory]
        [InlineData("=5&3", "&&")]
        [InlineData("=5|3", "||")]
        [InlineData("=1<<3", "^")]
        [InlineData("=~5", "!")]
        public void SolveEquation_BitOperator_IsRefusedWithAdvice(string equation, string advice)
        {
            CaeException exception = Assert.Throws<CaeException>(() => MyNCalc.SolveEquation(equation));
            Assert.Contains(advice, exception.Message);
        }
        [Theory]
        [InlineData("=(1,2)")]
        [InlineData("=2*")]
        [InlineData("=true*2")]
        public void SolveEquation_NotANumber_Throws(string equation)
        {
            Assert.Throws<CaeException>(() => MyNCalc.SolveEquation(equation));
        }
        [Fact]
        public void SolveEquation_UsesTheCurrentValueOfAParameter()
        {
            MyNCalc.SetParameterValue("width", 3.0);
            Assert.Equal(6, MyNCalc.SolveEquation("=2*width"));
            MyNCalc.SetParameterValue("width", 5.0);
            Assert.Equal(10, MyNCalc.SolveEquation("=2*width"));
        }
        [Fact]
        public void SolveEquation_UnknownParameter_Throws()
        {
            Assert.ThrowsAny<Exception>(() => MyNCalc.SolveEquation("=2*unknown"));
        }
        [Fact]
        public void SolveEquation_DottedNames_TakesTheLongestName()
        {
            MyNCalc.SetParameterValue("Box.X", 2.0);
            MyNCalc.SetParameterValue("Box.X.Max", 30.0);
            //
            Assert.Equal(32, MyNCalc.SolveEquation("=Box.X.Max+Box.X"));
            Assert.Equal(32, MyNCalc.SolveEquation("=[Box.X.Max]+[Box.X]"));
        }
        [Fact]
        public void SolveEquation_ParameterNamedPi_DoesNotReplaceTheConstant()
        {
            MyNCalc.SetParameterValue("pi", 3.0);
            Assert.Equal(Math.PI, MyNCalc.SolveEquation("=pi"));
            Assert.Equal(Math.PI, MyNCalc.SolveEquation("=Pi"));
        }
        [Fact]
        public void SolveArrayEquation_ArrayParameter_EvaluatesEachValue()
        {
            MyNCalc.SetParameterValue("a", 10.0);
            Assert.Equal(new double[] { 5 }, MyNCalc.SolveArrayEquation("=a/2"));
            MyNCalc.SetParameterValue("x", new double[] { 1, 2, 3 });
            Assert.Equal(new double[] { 10, 20, 30 }, MyNCalc.SolveArrayEquation("=a*x"));
            // An equation without the array gets a value for each of its items as well
            Assert.Equal(new double[] { 5, 5, 5 }, MyNCalc.SolveArrayEquation("=a/2"));
            Assert.Throws<CaeException>(() => MyNCalc.SolveArrayEquation("="));
        }
        [Fact]
        public void HasErrors_ReportsUsedParameters()
        {
            MyNCalc.SetParameterValue("a", 1.0);
            HashSet<string> names;
            //
            Assert.False(MyNCalc.HasErrors("=a+1", out names));
            Assert.Equal(new string[] { "a" }, names);
            Assert.True(MyNCalc.HasErrors("=a+b", out names));
            Assert.Contains("b", names);
            Assert.True(MyNCalc.HasErrors("=a+", out names));
            Assert.False(MyNCalc.HasErrors("", out names));
        }
        [Fact]
        public void ConvertWithEqualSign_MarksOnlyAnEquation()
        {
            string equation = " 2+3 ";
            string number = "2.5";
            //
            Assert.Equal(5, MyNCalc.ConvertWithEqualSign(ref equation, x => MyNCalc.ConvertFromString(x, null)));
            Assert.Equal("=2+3", equation);
            Assert.Equal(2.5, MyNCalc.ConvertWithEqualSign(ref number, x => MyNCalc.ConvertFromString(x, null)));
            Assert.Equal("2.5", number);
        }
        [Fact]
        public void Dist_CallsTheRegisteredFunction()
        {
            Func<int, int, double> dist = MyNCalc.Dist;
            try
            {
                MyNCalc.Dist = (id1, id2) => 100 * id1 + id2;
                Assert.Equal(1203, MyNCalc.SolveEquation("=dist(12, 3)"));
                Assert.ThrowsAny<Exception>(() => MyNCalc.SolveEquation("=Dist(12)"));
                MyNCalc.Dist = null;
                Assert.True(double.IsNaN(MyNCalc.SolveEquation("=Dist(12, 3)")));
            }
            finally
            {
                MyNCalc.Dist = dist;
            }
        }
    }
}
