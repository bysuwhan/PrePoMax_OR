// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class EquationPowerTests
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData("a+b", "a+b")]
        [InlineData("2^3", "2**3")]
        [InlineData("2 ^ 3", "2 ** 3")]
        [InlineData("2^-a", "2**(-a)")]
        [InlineData("2^-a*3", "2**(-a)*3")]
        [InlineData("2^-(a+b)*3", "2**(-(a+b))*3")]
        [InlineData("10**-3**2", "10**(-3**2)")]
        [InlineData("2^-1.5e-3+1", "2**(-1.5e-3)+1")]
        [InlineData("max(2^-1,3)", "max(2**(-1),3)")]
        [InlineData("2^-sin(x)", "2**(-sin(x))")]
        [InlineData("2^-a^-b", "2**(-a**(-b))")]
        [InlineData("a^-1 and b", "a**(-1 )and b")]
        public void Convert_ReturnsNCalcPower(string expression, string expected)
        {
            Assert.Equal(expected, EquationPower.Convert(expression));
        }
        [Theory]
        [InlineData("[a^b]+1")]
        [InlineData("{a^-b}+1")]
        [InlineData("'a^b'")]
        public void Convert_NameOrText_IsUnchanged(string expression)
        {
            Assert.Equal(expression, EquationPower.Convert(expression));
        }
    }
}
