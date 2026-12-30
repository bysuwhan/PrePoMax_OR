// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Numerics;

namespace CaeGlobals
{
    // One phase angle shared by every component and node of an instantaneous harmonic result.
    public readonly struct HarmonicProjection
    {
        // Variables                                                                                                                
        private static readonly HarmonicProjection[] _cycle = CreateCycle();
        private readonly double _cos;
        private readonly double _sin;


        // Constructor                                                                                                              
        private HarmonicProjection(double angleDeg)
        {
            // Reduce to the nearest axis. Quarter turns are exact and opposite angles use identical weights.
            double angle = angleDeg % 360;
            double quadrant = Math.Round(angle / 90);
            double offset = angle - 90 * quadrant;
            (double sin, double cos) = Math.SinCos(offset * (Math.PI / 180));
            if (Math.Abs(offset) == 45) sin = Math.CopySign(cos, offset);
            switch ((int)quadrant & 3)
            {
                case 0: _cos = cos; _sin = sin; break;
                case 1: _cos = -sin; _sin = cos; break;
                case 2: _cos = -cos; _sin = -sin; break;
                default: _cos = sin; _sin = -cos; break;
            }
        }


        // Static methods                                                                                                           
        private static HarmonicProjection[] CreateCycle()
        {
            HarmonicProjection[] cycle = new HarmonicProjection[361];
            for (int i = 0; i < cycle.Length; i++) cycle[i] = new HarmonicProjection(i);
            return cycle;
        }
        public static HarmonicProjection FromDegrees(double angleDeg)
        {
            if (angleDeg >= 0 && angleDeg <= 360 && angleDeg == (int)angleDeg) return _cycle[(int)angleDeg];
            return new HarmonicProjection(angleDeg);
        }


        // Methods                                                                                                                  
        public double Evaluate(double real, double imaginary)
        {
            return real * _cos - imaginary * _sin;
        }
        public float Evaluate(float real, float imaginary)
        {
            return (float)(real * _cos - imaginary * _sin);
        }
        public Vector<float> Evaluate(Vector<float> real, Vector<float> imaginary)
        {
            Vector.Widen(real, out Vector<double> r0, out Vector<double> r1);
            Vector.Widen(imaginary, out Vector<double> i0, out Vector<double> i1);
            return Vector.Narrow(r0 * _cos - i0 * _sin, r1 * _cos - i1 * _sin);
        }
    }
}
