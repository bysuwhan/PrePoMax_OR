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
    partial class CRotateModelParts
    {
        // Constructor                                                                                                              
        public CRotateModelParts(SerializationInfo info, StreamingContext context)
           : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_partNames":
                        _partNames = (string[])entry.Value;
                        break;
                    case "_rotateCenter":
                        _rotateCenter = (double[])entry.Value;
                        break;
                    case "_rotateAxis":
                        _rotateAxis = (double[])entry.Value;
                        break;
                    case "_rotateAngle":
                        _rotateAngle = (double)entry.Value;
                        break;
                    case "_copy":   // Compatibility for version v.2.4.3
                        _numberOfCopies = (bool)entry.Value ? 1 : -1;
                        break;
                    case "_numberOfCopies":
                        _numberOfCopies = (int)entry.Value;
                        break;
                }
            }
        }
    }
}
