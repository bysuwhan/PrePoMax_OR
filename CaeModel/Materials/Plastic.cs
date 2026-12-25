// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace CaeModel
{
    [PmxType(3182)]
    public enum PlasticHardening
    {
        Isotropic,
        Kinematic,
        Combined
    }

    [PmxType(3183)]
    public class Plastic : MaterialProperty
    {
        // Variables                                                                                                                
        [PmxKey(0)] private EquationContainer[][] _stressStrainTemp;        //ISerializable
        [PmxKey(1)] private PlasticHardening _hardening;                    //ISerializable


        [PmxKey(2)] private bool _rtcl;
        [PmxKey(3)] private double _epsCal;

        [PmxKey(4)] private double _combinedHardening;

        public const double DefaultCombinedHardening = 0.5;
        public double CombinedHardening
        {
            // Older projects lack this field. The endpoints belong to the two pure hardening rules.
            get => _combinedHardening == 0 ? DefaultCombinedHardening : _combinedHardening;
            set => _combinedHardening = ValidateCombinedHardening(value);
        }
        public static double ValidateCombinedHardening(double value)
        {
            if (!(value > 0 && value < 1))
                throw new CaeException("Combined hardening requires C_hard strictly between 0 and 1.");
            return value;
        }

        public bool Rtcl { get => _rtcl; set => _rtcl = value; }
        public double EpsCal
        {
            // Earlier PMX files have no EPScal field.
            get => _epsCal == 0 ? 0.8 : _epsCal;
            set => _epsCal = ValidateEpsCal(value);
        }
        public static double ValidateEpsCal(double value)
        {
            if (!double.IsFinite(value) || value <= 0)
                throw new CaeException("EPScal must be a positive finite number.");
            return value;
        }

        // Properties                                                                                                               
        public EquationContainer[][] StressStrainTemp { get { return _stressStrainTemp; } set { SetStressStrainTemp(value); } }
        public PlasticHardening Hardening { get { return _hardening; } set {_hardening = value; } }


        // Constructors                                                                                                             
        public Plastic(double[][] stressStrainTemp)
        {
            SetStressStrainTemp(stressStrainTemp, false);
            _hardening = PlasticHardening.Isotropic;
        }
        public Plastic(EquationContainer[][] stressStrainTemp)
        {
            SetStressStrainTemp(stressStrainTemp, false);
            _hardening = PlasticHardening.Isotropic;
        }
        public Plastic(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "_stressStrainTemp":
                    case "<StressStrainTemp>k__BackingField":       // Compatibility for version v1.4.0
                        // Compatibility for version v1.4.0
                        if (entry.Value is double[][] values)
                            SetStressStrainTemp(values, false);
                        else
                            SetStressStrainTemp((EquationContainer[][])entry.Value, false);
                        break;
                    case "_hardening":
                    case "<Hardening>k__BackingField":              // Compatibility for version v1.4.0
                        _hardening = (PlasticHardening)entry.Value; break;
                    default:
                        break;
                }
            }
        }


        // Methods                                                                                                                  
        [OnDeserialized]
        private void RestoreEquationCallbacks(StreamingContext context)
        {
            SetStressStrainTemp(_stressStrainTemp, false);
        }
        private void SetStressStrainTemp(double[][] value, bool checkEquation = true)
        {
            _stressStrainTemp = new EquationContainer[value.Length][];
            //
            for (int i = 0; i < value.Length; i++)
            {
                _stressStrainTemp[i] = new EquationContainer[3];
                _stressStrainTemp[i][0] = new EquationContainer(typeof(StringPressureConverter), value[i][0]);
                _stressStrainTemp[i][1] = new EquationContainer(typeof(StringDoubleConverter), value[i][1]);
                _stressStrainTemp[i][2] = new EquationContainer(typeof(StringTemperatureConverter), value[i][2]);
            }
            SetStressStrainTemp(_stressStrainTemp, checkEquation);
        }
        private void SetStressStrainTemp(EquationContainer[][] value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _stressStrainTemp, value, null, checkEquation);
        }
        // IContainsEquations
        public override void CheckEquations()
        {
            for (int i = 0; i < _stressStrainTemp.Length; i++)
            {
                _stressStrainTemp[i][0].CheckEquation();
                _stressStrainTemp[i][1].CheckEquation();
            }
        }
    }
}
