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

namespace CaeModel
{
    [PmxType(3268)]
    public partial class RadiationHeatTransfer : Load
    {
        // Variables                                                                                                                
        [PmxKey(0)] private string _surfaceName;
        [PmxKey(1)] private RegionTypeEnum _regionType;
        [PmxKey(2)] private bool _cavityRadiation;
        [PmxKey(3)] private string _cavityName;
        [PmxKey(4)] private EquationContainer _sinkTemperature;
        [PmxKey(5)] private EquationContainer _emissivity;
        [PmxKey(6)] protected string _emissivityAmplitudeName;


        // Properties                                                                                                               
        public override string RegionName { get { return _surfaceName; } set { _surfaceName = value; } }
        public override RegionTypeEnum RegionType { get { return _regionType; } set { _regionType = value; } }
        public string SurfaceName { get { return _surfaceName; } set { _surfaceName = value; } }
        //
        public bool CavityRadiation { get { return _cavityRadiation; } set { _cavityRadiation = value; } }
        public string CavityName
        {
            get { return _cavityName; }
            set
            {
                if (value.Length > 3) _cavityName = value.Substring(0, 3);
                else _cavityName = value;
            }
        }
        public EquationContainer SinkTemperature
        {
            get { return _sinkTemperature; }
            set { SetSinkTemperature(value); }
        }
        public EquationContainer Emissivity
        {
            get { return _emissivity; }
            set { SetEmissivity(value); }
        }
        public string EmissivityAmplitudeName
        {
            get
            {
                if (_emissivityAmplitudeName == null) return Amplitude.DefaultAmplitudeName;
                else return _emissivityAmplitudeName;
            }
            set
            {
                _emissivityAmplitudeName = value;
                if (_emissivityAmplitudeName == Amplitude.DefaultAmplitudeName) _emissivityAmplitudeName = null;
            }
        }


        // Constructors                                                                                                             
        public RadiationHeatTransfer(string name, string surfaceName, RegionTypeEnum regionType, double sinkTemperature,
                                     double emissivity, bool twoD)
            : base(name, twoD) 
        {
            _surfaceName = surfaceName;
            _regionType = regionType;
            //
            _cavityRadiation = false;
            _cavityName = null;
            SinkTemperature = new EquationContainer(typeof(StringTemperatureConverter), sinkTemperature);
            Emissivity = new EquationContainer(typeof(StringDoubleConverter), emissivity);
            _emissivityAmplitudeName = null;
        }


        // Methods                                                                                                                  
        [OnDeserialized]
        private void RestoreEquationCallbacks(StreamingContext context)
        {
            SetSinkTemperature(_sinkTemperature, false);
            SetEmissivity(_emissivity, false);
        }
        private void SetSinkTemperature(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _sinkTemperature, value, null, checkEquation);
        }
        private void SetEmissivity(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _emissivity, value, CheckEmissivity, checkEquation);
        }
        //
        private double CheckEmissivity(double value)
        {
            if (value < 0) return 0;
            else if (value > 1) return 1;
            else return value;
        }
        // IContainsEquations
        public override void CheckEquations()
        {
            base.CheckEquations();
            //
            _sinkTemperature.CheckEquation();
            _emissivity.CheckEquation();
        }
    }
}
