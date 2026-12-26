// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using CaeMesh;
using Xunit;

namespace PrePoMax.Tests
{
    public class CalculixNameShortenerTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void GetShortenedName_UpToTheLimit_IsUnchanged()
        {
            string name = new string('a', CalculixNameShortener.MaxNameLength);
            Assert.Same(name, CalculixNameShortener.GetShortenedName(name));
            Assert.Null(CalculixNameShortener.GetShortenedName(null));
        }
        [Fact]
        public void GetShortenedName_LongNames_StayDifferent()
        {
            string start = new string('a', CalculixNameShortener.MaxNameLength);
            string first = CalculixNameShortener.GetShortenedName(start + "1");
            string second = CalculixNameShortener.GetShortenedName(start + "2");
            //
            Assert.Equal(CalculixNameShortener.MaxNameLength, first.Length);
            Assert.NotEqual(first, second);
            Assert.Matches("^a{70}_[0-9A-F]{8}$", first);
        }
        [Fact]
        public void GetShortenedName_HashIgnoresCase()
        {
            string name = "Surface_" + new string('x', 100);
            string upper = CalculixNameShortener.GetShortenedName(name.ToUpper());
            Assert.Equal(upper, CalculixNameShortener.GetShortenedName(name).ToUpper());
        }
        [Fact]
        public void GetFullName_FindsTheNameOfAShortenedOne()
        {
            string fullName = "Internal_Selection-1_" + new string('b', 80);
            string shortName = CalculixNameShortener.GetShortenedName(fullName);
            Dictionary<string, string> fullNames =
                CalculixNameShortener.GetHashSuffixFullNames(new string[] { "Short", null, fullName });
            //
            Assert.Equal(fullName, CalculixNameShortener.GetFullName(shortName, fullNames));
            // CalculiX prints the names in upper case
            Assert.Equal(fullName, CalculixNameShortener.GetFullName(shortName.ToUpper(), fullNames));
            Assert.Equal("Other_name_1", CalculixNameShortener.GetFullName("Other_name_1", fullNames));
            Assert.Equal(shortName, CalculixNameShortener.GetFullName(shortName, null));
            // The same hash after another start is another name
            string otherName = "x" + shortName.Substring(1);
            Assert.Equal(otherName, CalculixNameShortener.GetFullName(otherName, fullNames));
        }
        [Theory]
        [InlineData('a', true)]
        [InlineData('7', true)]
        [InlineData('_', true)]
        [InlineData('(', true)]
        [InlineData(' ', false)]
        [InlineData(',', false)]
        [InlineData('*', false)]
        public void IsNameCharacter(char character, bool expected)
        {
            Assert.Equal(expected, CalculixNameShortener.IsNameCharacter(character));
        }
    }
}
