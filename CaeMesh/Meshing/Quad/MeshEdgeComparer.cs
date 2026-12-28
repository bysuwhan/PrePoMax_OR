// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;

namespace CaeMesh
{
    /// <summary>
    /// An edge packs two node indices into a long. Its default hash is their XOR, the same for half the consecutive
    /// pairs on a grid. Mix the indices separately so that finding an edge stays cheap even on long regular rows.
    /// </summary>
    internal sealed class MeshEdgeComparer : IEqualityComparer<long>
    {
        // Variables                                                                                                                
        public static readonly MeshEdgeComparer Instance = new MeshEdgeComparer();


        // Methods                                                                                                                  
        public bool Equals(long x, long y)
        {
            return x == y;
        }
        public int GetHashCode(long edge)
        {
            return HashCode.Combine((int)(edge >> 32), (int)edge);
        }
    }
}
