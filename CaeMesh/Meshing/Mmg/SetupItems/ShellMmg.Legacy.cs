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
    public partial class ShellMmg
    {
        // Constructor                                                                                                              
        public ShellMmg(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            Reset();
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_relativeSize":
                        _relativeSize = (bool)entry.Value; break;
                    case "_relativeHausdorff":
                        _relativeHausdorff = (double)entry.Value; break;
                    case "_hausdorff":
                        _hausdorff = (double)entry.Value; break;
                    case "_keepModelEdges":
                        _keepModelEdges = (bool)entry.Value; break;
                    default:
                        break;
                }
            }
        }
    }
}
