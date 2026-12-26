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
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace CaeModel
{
    [PmxType(3020)]
    public partial class Tie : Constraint
    {
        // Static variables                                                                                                         
        public static readonly double InitialPositionTolerance = 0.05;


        // Variables                                                                                                                
        private static string _nonNegative = "The value must be larger or equal to 0.";
        [PmxKey(0)] private EquationContainer _positionTolerance;
        [PmxKey(1)] private bool _adjust;


        // Properties                                                                                                               
        public EquationContainer PositionTolerance { get { return _positionTolerance; } set { SetPositionTolerance(value); } }
        public bool Adjust { get { return _adjust; } set { _adjust = value; } }       
        

        // Constructors                                                                                                             
        public Tie(string name, string masterSurfaceName, RegionTypeEnum masterRegionType,
                   string slaveSurfaceName, RegionTypeEnum slaveRegionType, bool twoD)
           : this(name, double.NaN, true, masterSurfaceName, masterRegionType, slaveSurfaceName, slaveRegionType, twoD)
        {
        }
        public Tie(string name, double positionTolerance, bool adjust, string masterSurfaceName, RegionTypeEnum masterRegionType,
                   string slaveSurfaceName, RegionTypeEnum slaveRegionType, bool twoD)
            : base(name, masterSurfaceName, masterRegionType, slaveSurfaceName, slaveRegionType, twoD)
        {
            if (masterRegionType == RegionTypeEnum.SurfaceName && slaveRegionType == RegionTypeEnum.SurfaceName &&
                slaveSurfaceName == masterSurfaceName) throw new CaeException("Master and slave surface names must be different.");
            //
            PositionTolerance = new EquationContainer(typeof(StringLengthDefaultConverter), positionTolerance);
            _adjust = adjust;
        }


        // Methods                                                                                                                  
        [OnDeserialized]
        private void RestoreEquationCallbacks(StreamingContext context)
        {
            SetPositionTolerance(_positionTolerance, false);
        }
        private void SetPositionTolerance(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _positionTolerance, value, CheckPositionTolerance, checkEquation);
        }
        //
        private double CheckPositionTolerance(double value)
        {
            if (double.IsNaN(value) || value >= 0) return value;
            else throw new CaeException(_nonNegative);
        }
        public override void CheckEquations()
        {
            _positionTolerance.CheckEquation();
        }
        //
        public void SwapMasterSlave()
        {
            if (_name.Contains(Globals.MasterSlaveSeparator))
            {
                string[] tmp = _name.Split(new string[] { Globals.MasterSlaveSeparator }, StringSplitOptions.None);
                if (tmp.Length == 2) _name = tmp[1] + Globals.MasterSlaveSeparator + tmp[0];
            }
            //
            RegionTypeEnum tmpRegionType = MasterRegionType;
            MasterRegionType = SlaveRegionType;
            SlaveRegionType = tmpRegionType;
            //
            string tmpSurfaceName = MasterRegionName;
            MasterRegionName = SlaveRegionName;
            SlaveRegionName = tmpSurfaceName;
            //
            int[] tmpCreationIds = MasterCreationIds;
            MasterCreationIds = SlaveCreationIds;
            SlaveCreationIds = tmpCreationIds;
            //
            Selection tmpCreationData = MasterCreationData;
            MasterCreationData = SlaveCreationData;
            SlaveCreationData = tmpCreationData;
        }


    }
}
