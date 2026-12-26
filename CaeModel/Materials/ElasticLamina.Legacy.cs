// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Runtime.Serialization;
using CaeGlobals;

namespace CaeModel
{
    public partial class ElasticLamina
    {
        // Constructor                                                                                                              
        public ElasticLamina(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_laminaConstantsTemp":
                        if (entry.Value is double[][] values)
                            SetLaminaConstantsTemp(values, false);
                        else
                            SetLaminaConstantsTemp((EquationContainer[][])entry.Value, false);
                        break;
                    default:
                        break;
                }
            }
        }
    }
}
