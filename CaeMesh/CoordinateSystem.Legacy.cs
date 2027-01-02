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
using System.Drawing;

namespace CaeMesh
{
    public partial class CoordinateSystem
    {
        // Constructor                                                                                                              
        public CoordinateSystem(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_type":
                        _type = (CoordinateSystemTypeEnum)entry.Value; break;
                    case "_x1":
                        SetX1((EquationContainer)entry.Value, false); break;
                    case "_y1":
                        SetY1((EquationContainer)entry.Value, false); break;
                    case "_z1":
                        SetZ1((EquationContainer)entry.Value, false); break;
                    case "_x2":
                        SetX2((EquationContainer)entry.Value, false); break;
                    case "_y2":
                        SetY2((EquationContainer)entry.Value, false); break;
                    case "_z2":
                        SetZ2((EquationContainer)entry.Value, false); break;
                    case "_x3":
                        SetX3((EquationContainer)entry.Value, false); break;
                    case "_y3":
                        SetY3((EquationContainer)entry.Value, false); break;
                    case "_z3":
                        SetZ3((EquationContainer)entry.Value, false); break;
                    case "_centerCreatedFrom":
                        _centerCreatedFrom = (CsPointCreatedFromEnum)entry.Value; break;
                    case "_pointXCreatedFrom":
                        _pointXCreatedFrom = (CsPointCreatedFromEnum)entry.Value; break;
                    case "_pointXYCreatedFrom":
                        _pointXYCreatedFrom = (CsPointCreatedFromEnum)entry.Value; break;
                    case "_centerCreationIds":
                        _centerCreationIds = (int[])entry.Value; break;
                    case "_centerCreationData":
                        _centerCreationData = (Selection)entry.Value; break;
                    case "_pointXCreationIds":
                        _pointXCreationIds = (int[])entry.Value; break;
                    case "_pointXCreationData":
                        _pointXCreationData = (Selection)entry.Value; break;
                    case "_pointXYCreationIds":
                        _pointXYCreationIds = (int[])entry.Value; break;
                    case "_pointXYCreationData":
                        _pointXYCreationData = (Selection)entry.Value; break;
                    case "_nameVisible":
                        _nameVisible = (bool)entry.Value; break;
                    case "_twoD":
                        _twoD = (bool)entry.Value; break;
                    case "_color":
                        _color = (Color)entry.Value; break;
                }
            }
            // Compatibility for version v2.1.2
            if (_centerCreationData == null) _centerCreatedFrom = CsPointCreatedFromEnum.Coordinates;
            if (_pointXCreationData == null) _pointXCreatedFrom = CsPointCreatedFromEnum.Coordinates;
            if (_pointXYCreationData == null) _pointXYCreatedFrom = CsPointCreatedFromEnum.Coordinates;
        }
    }
}
