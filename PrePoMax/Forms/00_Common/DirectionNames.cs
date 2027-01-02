// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Linq;
using DynamicTypeDescriptor;

namespace PrePoMax.Forms
{
    // The entries of a list that sets a direction along a coordinate axis
    internal static class DirectionNames
    {
        // Variables                                                                                                                
        public const string TwoPoints = "Two points";
        private const string Reverse = "Reverse";
        private static readonly string[] _axisNames = new string[] { "X", "Y", "Z" };


        // Methods                                                                                                                  
        public static void SetStandardValues(CustomPropertyDescriptor property, string[] otherNames, int numOfAxes,
                                             bool addReverse)
        {
            property.StatandardValues.Clear();
            foreach (string name in otherNames) property.StatandardValues.Add(new StandardValueAttribute(name));
            foreach (string name in _axisNames.Take(numOfAxes))
                property.StatandardValues.Add(new StandardValueAttribute(name));
            if (addReverse) property.StatandardValues.Add(new StandardValueAttribute(Reverse));
        }
        public static bool TryGetDirection(string name, double[] currentDirection, out double[] direction)
        {
            direction = null;
            int axisId = Array.IndexOf(_axisNames, name);
            if (axisId >= 0)
            {
                direction = new double[3];
                direction[axisId] = 1;
            }
            else if (name == Reverse) direction = currentDirection.Select(component => 0 - component).ToArray();
            //
            return direction != null;
        }
        public static string GetAxisName(double[] direction)
        {
            double length = Math.Sqrt(direction.Sum(component => component * component));
            for (int i = 0; i < direction.Length; i++)
            {
                if (length > 0 && Math.Abs(direction[i]) >= length * (1 - 1E-12))
                    return direction[i] > 0 ? _axisNames[i] : "-" + _axisNames[i];
            }
            return null;
        }
    }
}
