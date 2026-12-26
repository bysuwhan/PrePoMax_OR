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

namespace CaeModel
{
    public partial class Plastic
    {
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
    }
}
