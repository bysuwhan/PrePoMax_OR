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
using CaeGlobals;

namespace CaeModel
{
    [PmxType(3197)]
    public partial class GapSectionData : SectionData
    {
        // Static Variables                                                                                                         
        public static readonly string InitialSpringStiffness = "1E12 N/mm";
        public static readonly string InitialTensileForceAtNegativeInfinity = "0.001 N";


        // Variables                                                                                                                
        [PmxKey(0)] private double _clearance;
        [PmxKey(1)] private double[] _direction;
        [PmxKey(2)] private double _springStiffness;
        [PmxKey(3)] private double _tensileForceAtNegativeInfinity;


        // Properties                                                                                                               
        public double Clearance { get { return _clearance; } set { _clearance = value; } }
        public double[] Direction { get { return _direction; } set { _direction = value; } }
        public double SpringStiffness { get { return _springStiffness; } set { _springStiffness = value; } }
        public double TensileForceAtNegativeInfinity
        {
            get { return _tensileForceAtNegativeInfinity; }
            set { _tensileForceAtNegativeInfinity = value; }
        }


        // Constructors                                                                                                             
        public GapSectionData(string name, string elementSetName, double clearance, double[] direction,
                              double springStiffness, double tensileForceAtNegativeInfinity)
            : base(name, null, elementSetName, RegionTypeEnum.ElementSetName, 1)
        {
            _clearance = clearance;
            _direction = direction;
            _springStiffness = springStiffness;
            _tensileForceAtNegativeInfinity = tensileForceAtNegativeInfinity;
        }


    }
}
