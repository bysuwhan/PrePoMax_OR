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
    public partial class Joint
    {
        // Constructor                                                                                                              
        public Joint(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            // Defaults make the object tolerant of fields added in later versions.
            _jointType = JointTypeEnum.Hinge;
            _centerDefinition = JointCenterDefinitionEnum.MasterSurface;
            X = new EquationContainer(typeof(StringLengthConverter), 0);
            Y = new EquationContainer(typeof(StringLengthConverter), 0);
            Z = new EquationContainer(typeof(StringLengthConverter), 0);
            _axisDefinition = JointDefinitionEnum.MasterSurface;
            N1 = new EquationContainer(typeof(StringDoubleConverter), 0);
            N2 = new EquationContainer(typeof(StringDoubleConverter), 0);
            N3 = new EquationContainer(typeof(StringDoubleConverter), 1);
            _formulation = JointFormulationEnum.RigidBody;
            _stiffnessDefinition = JointStiffnessDefinitionEnum.FromModel;
            Stiffness = new EquationContainer(typeof(StringForcePerLengthConverter), 0);
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_formulation":
                        _formulation = (JointFormulationEnum)entry.Value; break;
                    case "_stiffnessDefinition":
                        _stiffnessDefinition = (JointStiffnessDefinitionEnum)entry.Value; break;
                    case "_stiffness":
                        SetStiffness((EquationContainer)entry.Value, false); break;
                    case "_jointType":
                        _jointType = (JointTypeEnum)entry.Value; break;
                    case "_centerDefinition":
                        _centerDefinition = (JointCenterDefinitionEnum)entry.Value; break;
                    case "_centerCreationIds":
                        _centerCreationIds = (int[])entry.Value; break;
                    case "_centerCreationData":
                        _centerCreationData = (Selection)entry.Value; break;
                    case "_x":
                        SetX((EquationContainer)entry.Value, false); break;
                    case "_y":
                        SetY((EquationContainer)entry.Value, false); break;
                    case "_z":
                        SetZ((EquationContainer)entry.Value, false); break;
                    case "_axisDefinition":
                        _axisDefinition = (JointDefinitionEnum)entry.Value; break;
                    case "_n1":
                        SetN1((EquationContainer)entry.Value, false); break;
                    case "_n2":
                        SetN2((EquationContainer)entry.Value, false); break;
                    case "_n3":
                        SetN3((EquationContainer)entry.Value, false); break;
                    default:
                        break;
                }
            }
        }
    }
}
