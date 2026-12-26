// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeModel;
using DynamicTypeDescriptor;
using System.ComponentModel;

namespace PrePoMax
{
    public partial class ViewPlastic
    {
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
    }
}
