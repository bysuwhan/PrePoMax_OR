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
    [PmxType(3271)]
    public abstract partial class VariablePressure : Load
    {
        // Variables                                                                                                                
        [PmxKey(0)] protected string _surfaceName;
        [PmxKey(1)] protected RegionTypeEnum _regionType;


        // Properties                                                                                                               
        public string SurfaceName { get { return _surfaceName; } set { _surfaceName = value; } }
        public override string RegionName { get { return _surfaceName; } set { _surfaceName = value; } }
        public override RegionTypeEnum RegionType { get { return _regionType; } set { _regionType = value; } }
        

        // Constructors                                                                                                             
        public VariablePressure(string name, string regionName, RegionTypeEnum regionType, bool twoD, bool complex, double phaseDeg,
                                bool constant = false)
            : base(name, twoD, complex, phaseDeg, constant)
        {
            _surfaceName = regionName;
            _regionType = regionType;
        }

        // Methods                                                                                                                  
        public abstract double GetPressureForPoint(FeModel model, double[] point);
        public abstract double[] GetPressuresForPoints(FeModel model, double[][] points);
    }
}
