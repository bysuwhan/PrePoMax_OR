// PrePoMax - Copyright (C) 2016-2026 Matej Borovinsek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinsek
// Contributors:

using System.Runtime.Serialization;
using CaeGlobals;

namespace CaeModel
{
    public partial class CyclicSymmetry
    {
        // Constructor                                                                                                              
        public CyclicSymmetry(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Defaults make the object tolerant of fields added in later versions.
            _regionName = "";
            _regionType = RegionTypeEnum.Selection;
            _creationIds = null;
            _creationData = null;
            _numberOfSectors = 2;
            _numberOfGraphSectors = 1;
            _checkSectorAngle = true;
            X = new EquationContainer(typeof(StringLengthConverter), 0);
            Y = new EquationContainer(typeof(StringLengthConverter), 0);
            Z = new EquationContainer(typeof(StringLengthConverter), 0);
            N1 = new EquationContainer(typeof(StringDoubleConverter), 0);
            N2 = new EquationContainer(typeof(StringDoubleConverter), 0);
            N3 = new EquationContainer(typeof(StringDoubleConverter), 1);
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_regionName":
                        _regionName = (string)entry.Value; break;
                    case "_regionType":
                        _regionType = (RegionTypeEnum)entry.Value; break;
                    case "_creationIds":
                        _creationIds = (int[])entry.Value; break;
                    case "_creationData":
                        _creationData = (Selection)entry.Value; break;
                    case "_numberOfSectors":
                        SetNumberOfSectors((int)entry.Value); break;
                    case "_numberOfGraphSectors":
                        SetNumberOfGraphSectors((int)entry.Value); break;
                    case "_checkSectorAngle":
                        _checkSectorAngle = (bool)entry.Value; break;
                    case "_x":
                        SetX(GetEquationContainer(entry.Value, typeof(StringLengthConverter)), false); break;
                    case "_y":
                        SetY(GetEquationContainer(entry.Value, typeof(StringLengthConverter)), false); break;
                    case "_z":
                        SetZ(GetEquationContainer(entry.Value, typeof(StringLengthConverter)), false); break;
                    case "_n1":
                        SetN1(GetEquationContainer(entry.Value, typeof(StringDoubleConverter)), false); break;
                    case "_n2":
                        SetN2(GetEquationContainer(entry.Value, typeof(StringDoubleConverter)), false); break;
                    case "_n3":
                        SetN3(GetEquationContainer(entry.Value, typeof(StringDoubleConverter)), false); break;
                    default:
                        break;
                }
            }
        }
    }
}
