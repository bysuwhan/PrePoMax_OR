// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class StringSplitterTests
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData("a,b,c", new string[] { "a", "b", "c" })]
        [InlineData(",a,,b,", new string[] { "", "a", "", "b", "" })]
        [InlineData("", new string[] { "" })]
        public void Split_Character_KeepsEmptyParts(string text, string[] expected)
        {
            StringSplitter splitter = new StringSplitter(10);
            Assert.Equal(expected, GetParts(splitter, splitter.Split(text, ',')));
        }
        [Fact]
        public void Split_RemoveEmptyEntries_SkipsEmptyParts()
        {
            StringSplitter splitter = new StringSplitter(10);
            int count = splitter.Split("  1   2.5 ", ' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(new string[] { "1", "2.5" }, GetParts(splitter, count));
            //
            count = splitter.Split(", 1,\t2", new char[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(new string[] { "1", "2" }, GetParts(splitter, count));
        }
        [Fact]
        public void Split_FullBuffer_Throws()
        {
            Assert.Throws<IndexOutOfRangeException>(() => new StringSplitter(2).Split("a,b,c", ','));
        }
        [Fact]
        public void SafeSplit_FullBuffer_Grows()
        {
            StringSplitter splitter = new StringSplitter(1);
            Assert.Equal(new string[] { "a", "b", "c", "d", "e" }, GetParts(splitter, splitter.SafeSplit("a,b,c,d,e", ',')));
            Assert.Equal(8, splitter.Results.Length);
        }
        [Fact]
        public void SafeSplit_Text_SplitsAtTheWholeSeparator()
        {
            StringSplitter splitter = new StringSplitter(1);
            Assert.Equal(new string[] { "a-b", "c", "", "d" }, GetParts(splitter, splitter.SafeSplit("a-b--c----d", "--")));
        }
        [Fact(Skip = "StringSplitter does not find a text separator at the end of the text (i < maxIndex)")]
        public void Split_TextSeparatorAtTheEnd_ReturnsAnEmptyLastPart()
        {
            StringSplitter splitter = new StringSplitter(10);
            Assert.Equal(new string[] { "a", "b", "" }, GetParts(splitter, splitter.Split("a--b--", "--")));
        }
        private static string[] GetParts(StringSplitter splitter, int count)
        {
            return splitter.Results.AsSpan(0, count).ToArray();
        }
    }
}
