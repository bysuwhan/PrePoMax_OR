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
    public partial class ViewPlastic : ViewMaterialProperty
    {
        // Variables                                                                                                                
        [PmxKey(0)] private List<PlasticDataPoint> _points;
        [PmxKey(1)] private PlasticHardening _hardening;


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
