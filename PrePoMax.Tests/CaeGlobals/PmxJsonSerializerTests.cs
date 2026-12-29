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
    public class PmxJsonSerializerTests
    {
        // Variables                                                                                                                
        private enum RenamedMember
        {
            None,
            [PmxFormerName("White")]
            Filled
        }


        // Methods                                                                                                                  
        [Fact]
        public void Deserialize_FormerMemberName_ReturnsTheRenamedMember()
        {
            Assert.Equal(RenamedMember.Filled, PmxJsonSerializer.Deserialize("\"White\"", typeof(RenamedMember)));
            Assert.Equal(RenamedMember.Filled, PmxJsonSerializer.Deserialize("\"Filled\"", typeof(RenamedMember)));
            Assert.Equal(RenamedMember.None, PmxJsonSerializer.Deserialize("\"None\"", typeof(RenamedMember)));
        }
        [Fact]
        public void Serialize_RenamedMember_WritesTheNewName()
        {
            Assert.Equal("\"Filled\"", PmxJsonSerializer.Serialize(RenamedMember.Filled).Trim());
        }
    }
}
