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

namespace FileInOut.Input
{
    // The solver ignores the case and all spaces of a keyword line, so the names are compared without them
    internal class InpKeywordLine
    {
        // Variables                                                                                                                
        private readonly string _line;
        private readonly string _keyword;
        private readonly Dictionary<string, string> _options;
        private readonly Dictionary<string, string> _optionTexts;


        // Properties                                                                                                               
        public string Line { get { return _line; } }
        public string Keyword { get { return _keyword; } }


        // Constructors                                                                                                             
        public InpKeywordLine(string line)
        {
            _line = line;
            _options = new Dictionary<string, string>();
            _optionTexts = new Dictionary<string, string>();
            //
            string[] record = line.Split(',');
            _keyword = Normalize(record[0]);
            for (int i = 1; i < record.Length; i++)
            {
                string option = record[i].Trim();
                if (option.Length == 0) continue;
                int index = option.IndexOf('=');
                string name = Normalize(index < 0 ? option : option.Substring(0, index));
                _options[name] = index < 0 ? "" : option.Substring(index + 1).Trim();
                _optionTexts[name] = option;
            }
        }


        // Methods                                                                                                                  
        public static string Normalize(string text)
        {
            return string.Concat(text.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        }
        public bool Has(string option)
        {
            return _options.ContainsKey(Normalize(option));
        }
        public string Get(string option)
        {
            _options.TryGetValue(Normalize(option), out string value);
            return string.IsNullOrEmpty(value) ? null : value;
        }
        public string GetUpper(string option)
        {
            string value = Get(option);
            return value == null ? null : Normalize(value);
        }
        public bool IsOn(string option)
        {
            return Has(option) && GetUpper(option) != "NO";
        }
        public int? GetInt(string option)
        {
            string value = Get(option);
            if (value == null) return null;
            return int.Parse(value, CultureInfo.InvariantCulture);
        }
        public double? GetDouble(string option)
        {
            string value = Get(option);
            if (value == null) return null;
            return ParseDouble(value);
        }
        public string[] GetOptionTextsExcept(IEnumerable<string> options)
        {
            HashSet<string> names = new HashSet<string>(options.Select(Normalize));
            return _optionTexts.Where(entry => !names.Contains(entry.Key)).Select(entry => entry.Value).ToArray();
        }
        public string GetLineWithout(string option)
        {
            string[] options = GetOptionTextsExcept(new string[] { option });
            string keyword = _line.Split(',')[0].Trim();
            return options.Length == 0 ? keyword : keyword + ", " + string.Join(", ", options);
        }
        public static double ParseDouble(string text)
        {
            // Fortran writes the exponent also with the letter D
            return double.Parse(text.Trim().Replace('D', 'E').Replace('d', 'E'), CultureInfo.InvariantCulture);
        }
        public static bool IsDouble(string text)
        {
            return double.TryParse(text.Trim().Replace('D', 'E').Replace('d', 'E'),
                                   NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out _);
        }
        public static string[] SplitDataLine(string line)
        {
            return line.Split(',').Select(field => field.Trim()).ToArray();
        }
    }
}
