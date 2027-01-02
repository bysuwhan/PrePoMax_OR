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
    public partial class LinearSpringSectionData
    {
        // Constructor                                                                                                              
        public LinearSpringSectionData(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_direction":
                        _direction = (int)entry.Value;
                        break;
                    case "_secondDirection":
                        _secondDirection = (int)entry.Value;
                        break;
                    case "_stiffness":
                        _stiffness = (double)entry.Value;
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
