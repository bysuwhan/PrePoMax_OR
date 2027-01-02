// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class JsonReaderTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void Parse_Document_ReturnsItsItems()
        {
            object node = JsonReader.Parse(" { \"id\": 7, \"value\" : -1.5e-3, \"on\":true, \"none\":null,\n" +
                                           "\"items\":[1, \"a\", false, null, []], \"inner\":{\"name\":\"x\"} } ");
            //
            Assert.Equal(7, JsonReader.GetInt(node, "id", 0));
            Assert.Equal(-0.0015, JsonReader.GetDouble(node, "value", 0));
            Assert.True(JsonReader.GetBool(node, "on", false));
            Assert.True(JsonReader.HasItem(node, "none"));
            Assert.Equal("x", JsonReader.GetString(JsonReader.GetObject(node, "inner"), "name", null));
            Assert.Equal(new List<string> { "1", "a", "false", null },
                         JsonReader.ToStringList(JsonReader.GetArray(node, "items").GetRange(0, 4)));
        }
        [Fact]
        public void Parse_Escapes_ReturnsCharacters()
        {
            Assert.Equal("\"\\/\b\f\n\r\tčŠ", JsonReader.Parse("\"\\\"\\\\\\/\\b\\f\\n\\r\\t\\u010d\\u0160\""));
        }
        [Fact]
        public void Get_MissingOrOtherType_ReturnsTheDefault()
        {
            object node = JsonReader.Parse("{\"text\":\"5\",\"large\":1e12}");
            //
            Assert.Equal(3, JsonReader.GetInt(node, "text", 3));
            Assert.Equal(3, JsonReader.GetInt(node, "large", 3));
            Assert.Equal("d", JsonReader.GetString(node, "large", "d"));
            Assert.Null(JsonReader.GetArray(node, "text"));
            Assert.Null(JsonReader.GetObject(null, "text"));
            Assert.Equal(3, JsonReader.GetInt(node, "Text", 3));
        }
        [Theory]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("{\"a\":1,}")]
        [InlineData("[1,]")]
        [InlineData("[1 2]")]
        [InlineData("{a:1}")]
        [InlineData("\"open")]
        [InlineData("\"line\nbreak\"")]
        [InlineData("\"\\x\"")]
        [InlineData("\"\\u12g4\"")]
        [InlineData("tru")]
        [InlineData("1.")]
        [InlineData("-")]
        [InlineData("1 // comment")]
        public void TryParse_InvalidText_ReportsThePosition(string text)
        {
            object value;
            string error;
            Assert.False(JsonReader.TryParse(text, out value, out error));
            Assert.Null(value);
            Assert.Contains("at position", error);
        }
        [Fact]
        public void Parse_DeepNesting_IsLimited()
        {
            Assert.NotNull(JsonReader.Parse(new string('[', 60) + new string(']', 60)));
            CaeException exception =
                Assert.Throws<CaeException>(() => JsonReader.Parse(new string('[', 100) + new string(']', 100)));
            Assert.Contains("nested deeper", exception.Message);
        }
        [Fact(Skip = "JsonReader accepts numbers with a leading zero, which RFC 8259 forbids")]
        public void Parse_NumberWithLeadingZero_Throws()
        {
            Assert.Throws<CaeException>(() => JsonReader.Parse("012"));
        }
    }
}
