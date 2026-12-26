// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeMesh
{
    public partial class RevolveMesh
    {
        // Constructor                                                                                                              
        public RevolveMesh(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // The axis, the angle and the full 360 degree model of the revolve mesher are found by the blocks now;
            // its source type is read by the sweep item
        }
    }
}
