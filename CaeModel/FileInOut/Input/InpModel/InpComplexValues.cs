// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Globalization;

namespace FileInOut.Input
{
    // The solver takes the real and the imaginary part of a value, the model its magnitude and phase
    internal static class InpComplexValues
    {
        // Methods                                                                                                                  
        public static void Combine(double[] real, double[] imaginary, out double[] values, out double phaseDeg, out bool[] used)
        {
            // The first largest value gives the phase; the values with an other phase are not used
            int reference = -1;
            double max = -1;
            for (int i = 0; i < imaginary.Length; i++)
            {
                if (double.IsNaN(imaginary[i])) continue;
                double magnitude = Math.Sqrt(real[i] * real[i] + imaginary[i] * imaginary[i]);
                if (magnitude > max * (1 + 1E-9))
                {
                    max = magnitude;
                    reference = i;
                }
            }
            double angle = max > 0 ? Math.Atan2(imaginary[reference], real[reference]) : 0;
            phaseDeg = Math.Round(angle * 180 / Math.PI, 10);
            if (phaseDeg < 0) phaseDeg += 360;
            //
            values = new double[imaginary.Length];
            used = new bool[imaginary.Length];
            for (int i = 0; i < imaginary.Length; i++)
            {
                if (double.IsNaN(imaginary[i])) continue;
                double residual = imaginary[i] * Math.Cos(angle) - real[i] * Math.Sin(angle);
                used[i] = Math.Abs(residual) <= 1E-9 * max;
                double value = real[i] * Math.Cos(angle) + imaginary[i] * Math.Sin(angle);
                values[i] = double.Parse(value.ToString("G14", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            }
        }
    }
}
