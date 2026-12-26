// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace CaeModel
{
    public partial class SurfaceSpring
    {
        // Constructor                                                                                                              
        public SurfaceSpring(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            bool compatibility140 = false;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_stiffnessPerArea":
                        _stiffnessPerArea = (bool)entry.Value; break;
                    case "_k1":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double) compatibility140 = true; break;
                            default:
                        break;
                }
            }
            //
            if (compatibility140) UpdateStiffnessPerArea();
        }
    }
}
