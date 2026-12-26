// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;

namespace PrePoMax.Commands
{
    partial class CMirrorModelParts
    {
        // Constructor                                                                                                              
        public CMirrorModelParts(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_partNames":
                        _partNames = (string[])entry.Value;
                        break;
                    case "_mirrorPoint":
                        _mirrorPoint = (double[])entry.Value;
                        break;
                    case "_mirrorDirection":
                        _mirrorDirection = (double[])entry.Value;
                        break;
                    case "_copy":
                        _copy = (bool)entry.Value;
                        break;
                }
            }
        }
    }
}
