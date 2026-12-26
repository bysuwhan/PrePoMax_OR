// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CaeMesh;
using CaeGlobals;


namespace CaeModel
{
    [PmxType(3019)]
    public partial class SurfaceSpring : SpringConstraint
    {
        // Variables                                                                                                                
        [PmxKey(0)] private bool _stiffnessPerArea;


        // Properties                                                                                                               
        public bool StiffnessPerArea { get { return _stiffnessPerArea; } set { SetStiffnessPerArea(value); } }


        // Constructors                                                                                                             
        public SurfaceSpring(string name, string regionName, RegionTypeEnum regionType, bool twoD, bool checkPositive)
            : base(name, regionName, regionType, twoD, checkPositive)
        {
            _stiffnessPerArea = false;
        }


        // Methods                                                                                                                  
        private void SetStiffnessPerArea(bool value)
        {
            _stiffnessPerArea = value;
            UpdateStiffnessPerArea();
        }
        private void UpdateStiffnessPerArea()
        {
            Type stringDoubleConverterType;
            if (_stiffnessPerArea) stringDoubleConverterType = typeof(StringForcePerVolumeConverter);
            else stringDoubleConverterType = typeof(StringForcePerLengthConverter);
            //
            K1.SetConverterType(stringDoubleConverterType);
            K2.SetConverterType(stringDoubleConverterType);
            K3.SetConverterType(stringDoubleConverterType);
        }
    }
}
