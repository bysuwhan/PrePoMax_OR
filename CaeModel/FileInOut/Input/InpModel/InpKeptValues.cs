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
using System.Globalization;
using System.Linq;
using System.Text;

namespace FileInOut.Input
{
    // The values of a keyword with too many different ones for the items of the model. They are written as a user keyword.
    internal class InpKeptValues : InpConditionData
    {
        // Variables                                                                                                                
        private readonly string _keyword;
        private readonly string _options;
        private readonly Dictionary<ValueTuple<int, string>, double[]> _values;
        private readonly Dictionary<ValueTuple<int, string>, double[]> _reachedValues;


        // Properties                                                                                                               
        public string Keyword { get { return _keyword; } }
        public string SecondAmplitudeName { get; set; }
        public bool AddFlux { get; set; }
        public int Count { get { return _values.Count; } }
        // The values by the node or element id and the degree of freedom or load label
        public Dictionary<ValueTuple<int, string>, double[]> Values { get { return _values; } }
        // Only the values that are not zero
        public Dictionary<ValueTuple<int, string>, double[]> ReachedValues { get { return _reachedValues; } }


        // Constructors                                                                                                             
        public InpKeptValues(string keyword, string options)
        {
            _keyword = keyword;
            _options = options;
            _values = new Dictionary<ValueTuple<int, string>, double[]>();
            _reachedValues = new Dictionary<ValueTuple<int, string>, double[]>();
            IsNew = true;
        }


        // Methods                                                                                                                  
        public bool HasOptions(string keyword, string options, string amplitudeName, string secondAmplitudeName, bool addFlux)
        {
            return _keyword == keyword && _options == options && AmplitudeName == amplitudeName &&
                   SecondAmplitudeName == secondAmplitudeName && AddFlux == addFlux;
        }
        public void Add(ValueTuple<int, string> key, double[] values, bool isAdded)
        {
            double[] existing;
            if (isAdded && _values.TryGetValue(key, out existing)) values = values.Zip(existing, (a, b) => a + b).ToArray();
            _values[key] = values;
        }
        public double[] Remove(ValueTuple<int, string> key)
        {
            double[] reached;
            if (!_values.TryGetValue(key, out double[] values)) return null;
            if (!_reachedValues.TryGetValue(key, out reached)) reached = new double[values.Length];
            _values.Remove(key);
            _reachedValues.Remove(key);
            return reached;
        }
        public string GetText()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("*" + _keyword[1] + _keyword.Substring(2).ToLower());
            if (AmplitudeName != null) sb.Append(", Amplitude=" + AmplitudeName);
            if (SecondAmplitudeName != null)
                sb.Append((_keyword == "*FILM" ? ", Film" : ", Radiation") + " amplitude=" + SecondAmplitudeName);
            if (AddFlux) sb.Append(", Add");
            sb.Append(_options);
            foreach (var entry in _values)
            {
                sb.AppendLine();
                sb.Append(entry.Key.Item1);
                if (entry.Key.Item2.Length > 0) sb.Append(", " + entry.Key.Item2);
                if (_keyword == "*BOUNDARY") sb.Append(", " + entry.Key.Item2);
                foreach (double value in entry.Value) sb.Append(", " + GetValueText(value));
            }
            return sb.ToString();
        }
        private static string GetValueText(double value)
        {
            // The solver reads the first 20 characters
            string text = value.ToString("R", CultureInfo.InvariantCulture);
            return text.Length <= 20 ? text : value.ToString("G13", CultureInfo.InvariantCulture);
        }
    }
}
