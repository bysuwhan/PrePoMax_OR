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
using System.ComponentModel;
using DynamicTypeDescriptor;
using CaeModel;
using CaeGlobals;

namespace PrePoMax
{
    [PmxType(10375)]
    public class ViewPlastic : ViewMaterialProperty
    {
        // Variables                                                                                                                
        [PmxKey(0)] private List<PlasticDataPoint> _points;
        [PmxKey(1)] private PlasticHardening _hardening;


        [PmxKey(2)] private bool _rtcl;
        [PmxKey(3)] private double _epsCal;

        [PmxKey(4)] private double _combinedHardening;

        [Category("OpenRadioss")]
        [DisplayName("Combined hardening (C_hard)")]
        [Description("Enter a value above 0 and below 1. Values closer to 1 give more weight to kinematic hardening.")]
        public double CombinedHardening
        {
            get => _combinedHardening;
            set => _combinedHardening = Plastic.ValidateCombinedHardening(value);
        }

        [Category("OpenRadioss")]
        [DisplayName("RTCL failure")]
        [Description("Enable the RTCL failure model for this plastic material in OpenRadioss.")]
        [RefreshProperties(RefreshProperties.All)]
        public bool Rtcl
        {
            get => _rtcl;
            set
            {
                _rtcl = value;
                DynamicCustomTypeDescriptor.GetProperty(nameof(EpsCal)).SetIsBrowsable(value);
            }
        }
        [Category("OpenRadioss")]
        [DisplayName("EPScal")]
        [Description("Equivalent plastic strain at failure in uniaxial tension for RTCL. Enter a positive dimensionless value.")]
        public double EpsCal { get => _epsCal; set => _epsCal = Plastic.ValidateEpsCal(value); }

        // Properties                                                                                                               
        public override string Name
        {
            get { return "Plastic"; }
        }
        //
        [Browsable(false)]
        public List<PlasticDataPoint> DataPoints { get { return _points; } set { _points = value; } }
        //
        [CategoryAttribute("Data")]
        [Description("Select the hardening rule.")]
        [RefreshProperties(RefreshProperties.All)]
        public PlasticHardening Hardening
        {
            get => _hardening;
            set
            {
                _hardening = value;
                DynamicCustomTypeDescriptor.GetProperty(nameof(CombinedHardening))
                                           .SetIsBrowsable(value == PlasticHardening.Combined);
            }
        }


        // Constructors                                                                                                             
        public ViewPlastic(Plastic plastic)
        {
            _rtcl = plastic.Rtcl;
            _epsCal = plastic.EpsCal;
            _points = new List<PlasticDataPoint>();
            for (int i = 0; i < plastic.StressStrainTemp.Length; i++)
            {                
                _points.Add(new PlasticDataPoint(plastic.StressStrainTemp[i][0],
                                                 plastic.StressStrainTemp[i][1],
                                                 plastic.StressStrainTemp[i][2]));
            }
            _combinedHardening = plastic.CombinedHardening;
            //
            base.DynamicCustomTypeDescriptor = ProviderInstaller.Install(this);
            Hardening = plastic.Hardening;
            DynamicCustomTypeDescriptor.RenameBooleanPropertyToOnOff(nameof(Rtcl));
            DynamicCustomTypeDescriptor.GetProperty(nameof(EpsCal)).SetIsBrowsable(Rtcl);
        }


        // Methods                                                                                                                  
        public override MaterialProperty GetBase()
        
        {
            int i = 0;
            EquationContainer[][] stressStrainTemp = new EquationContainer[_points.Count][];
            //
            foreach (PlasticDataPoint point in _points)
            {
                stressStrainTemp[i] = new EquationContainer[3];
                stressStrainTemp[i][0] = point.Stress;
                stressStrainTemp[i][1] = point.Strain;
                stressStrainTemp[i][2] = point.Temperature;
                i++;
            }
            Plastic plastic = new Plastic(stressStrainTemp);
            plastic.Hardening = _hardening;
            plastic.CombinedHardening = CombinedHardening;
            plastic.Rtcl = Rtcl;
            plastic.EpsCal = EpsCal;
            //
            return plastic;
        }
    }
}
