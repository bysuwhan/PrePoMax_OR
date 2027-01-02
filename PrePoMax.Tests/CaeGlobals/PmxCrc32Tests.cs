// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Text;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class PmxCrc32Tests
    {
        // Methods                                                                                                                  
        [Fact]
        public void Compute_CheckValue_IsTheOneOfZlib()
        {
            Assert.Equal(0xCBF43926u, PmxCrc32.Compute(Encoding.ASCII.GetBytes("123456789")));
            Assert.Equal(0u, PmxCrc32.Compute(new byte[0]));
        }
        [Fact]
        public void Compute_Part_IgnoresTheRest()
        {
            byte[] bytes = Encoding.ASCII.GetBytes("xx123456789yyy");
            Assert.Equal(0xCBF43926u, PmxCrc32.Compute(bytes, 2, 9));
        }
        [Fact]
        public void Compute_LargeBlock_CombinesTheParts()
        {
            // Large enough to be split between threads, and not a multiple of their number
            byte[] bytes = new byte[13 * 1024 * 1024 + 7];
            new Random(1).NextBytes(bytes);
            Assert.Equal(ComputeBitwise(bytes), PmxCrc32.Compute(bytes));
        }
        private static uint ComputeBitwise(byte[] bytes)
        {
            uint crc = 0xFFFFFFFFu;
            foreach (byte value in bytes)
            {
                crc ^= value;
                for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
            }
            return ~crc;
        }
    }
}
