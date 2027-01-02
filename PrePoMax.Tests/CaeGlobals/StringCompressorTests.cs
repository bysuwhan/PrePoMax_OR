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
    public class StringCompressorTests
    {
        // Methods                                                                                                                  
        [Theory]
        [InlineData("")]
        [InlineData("a")]
        [InlineData("Borovinšek, °C, \U0001F600\r\n")]
        public void Decompress_ReturnsTheText(string text)
        {
            Assert.Equal(text, StringCompressor.DecompressString(StringCompressor.CompressString(text)));
        }
        [Fact]
        public void Compress_LongText_IsShorterAndReadWhole()
        {
            // Longer than one read of the decompressing stream
            string text = string.Concat(System.Linq.Enumerable.Range(0, 100000));
            string compressed = StringCompressor.CompressString(text);
            //
            Assert.True(compressed.Length < text.Length);
            Assert.Equal(text, StringCompressor.DecompressString(compressed));
        }
        [Fact]
        public void Compress_StartsWithTheLengthInBytes()
        {
            byte[] bytes = Convert.FromBase64String(StringCompressor.CompressString("š1"));
            Assert.Equal(3, BitConverter.ToInt32(bytes, 0));
        }
        [Fact]
        public void Decompress_OtherText_Throws()
        {
            Assert.Throws<FormatException>(() => StringCompressor.DecompressString("not base 64!"));
        }
    }
}
