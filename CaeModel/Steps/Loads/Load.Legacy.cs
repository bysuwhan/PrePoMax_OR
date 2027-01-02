// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System.Drawing;
using System.Runtime.Serialization;

namespace CaeModel
{
    public abstract partial class Load
    {
        // Constructor                                                                                                              
        public Load(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Compatibility for version v1.4.0
            PhaseDeg = new EquationContainer(typeof(StringAngleDegConverter), 0);
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_creationIds":
                    case "Load+_creationIds":       // Compatibility for version v1.4.0
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                    case "Load+_creationData":      // Compatibility for version v1.4.0
                        _creationData = (Selection)entry.Value; break;
                    case "_twoD":
                    case "Load+_twoD":              // Compatibility for version v1.4.0
                        _twoD = (bool)entry.Value; break;
                    case "_amplitudeName":
                    case "Load+_amplitudeName":     // Compatibility for version v1.4.0
                        _amplitudeName = (string)entry.Value; break;
                    case "_coordinateSystemName":
                        _coordinateSystemName = (string)entry.Value; break;
                    case "_complex":
                    case "Load+_complex":           // Compatibility for version v1.4.0
                        _complex = (bool)entry.Value; break;
                    case "_phaseDeg":
                    case "Load+_phaseDeg":          // Compatibility for version v1.4.0
                        // Compatibility for version v1.4.0
                        if (entry.Value is double valuePhase)
                            PhaseDeg = new EquationContainer(typeof(StringAngleDegConverter), valuePhase);
                        else
                            SetPhaseDeg((EquationContainer)entry.Value, false);
                        break;
                    case "_color":
                    case "Load+_color":             // Compatibility for version v1.4.0
                        _color = (Color)entry.Value; break;
                    default:
                        break;
                }
            }
            // Compatibility for version v1.3.5
            if (_phaseDeg == null)
            {
                PhaseDeg = new EquationContainer(typeof(StringAngleDegConverter), 0);
            }
        }
    }
}
