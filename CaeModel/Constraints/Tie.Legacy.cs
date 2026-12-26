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
    public partial class Tie
    {
        // Constructor                                                                                                              
        public Tie(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            bool foundPosTol = false;   // Compatibility for version v1.4.0 ?
            bool foundAdjust = false;   // Compatibility for version v1.4.0 ?
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_positionTolerance":
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valueDouble)
                        {
                            if (valueDouble < 0) valueDouble = double.NaN; // Compatibility for version v1.4.0 ?
                            PositionTolerance = new EquationContainer(typeof(StringLengthDefaultConverter), valueDouble);
                        }
                        else
                            SetPositionTolerance((EquationContainer)entry.Value, false);
                        foundPosTol = true;
                        break;
                    case "_adjust":
                        _adjust = (bool)entry.Value; foundAdjust = true; break;
                    // Compatibility for version v1.1.1
                    case "_masterSurfaceName":
                        MasterRegionName = (string)entry.Value; break;
                    // Compatibility for version v1.1.1
                    case "_slaveSurfaceName":
                        SlaveRegionName = (string)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.4.0 ?
            if (!foundPosTol) PositionTolerance = new EquationContainer(typeof(StringLengthDefaultConverter), double.NaN);
            if (!foundAdjust) _adjust = true;
        }
    }
}
