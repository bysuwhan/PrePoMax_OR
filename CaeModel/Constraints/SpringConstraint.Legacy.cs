// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Runtime.Serialization;

namespace CaeModel
{
    public abstract partial class SpringConstraint
    {
        // Constructor                                                                                                              
        public SpringConstraint(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for version v1.5.2
            _checkPositive = false;
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_checkPositive":
                        _checkPositive = (bool)entry.Value; break;
                    case "_k1":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueK1)
                            K1 = new EquationContainer(typeof(StringForcePerLengthConverter), valueK1);
                        else
                            SetK1((EquationContainer)entry.Value, false);
                        break;
                    case "_k2":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueK2)
                            K2 = new EquationContainer(typeof(StringForcePerLengthConverter), valueK2);
                        else
                            SetK2((EquationContainer)entry.Value, false);
                        break;
                    case "_k3":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueK3)
                            K3 = new EquationContainer(typeof(StringForcePerLengthConverter), valueK3);
                        else
                            SetK3((EquationContainer)entry.Value, false);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
