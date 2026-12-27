// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.Collections.Generic;

namespace FileInOut.Input
{
    internal abstract class InpConditionData
    {
        // Variables                                                                                                                
        private readonly List<string> _lines = new List<string>();


        // Properties                                                                                                               
        public string Name { get; set; }
        public bool IsNew { get; set; }
        public string AmplitudeName { get; set; }
        // The values the solver applied at the end of the last step it solved in time; NaN is an unknown value
        public double[] Reached { get; set; }
        public bool IsReachedUnknown { get; set; }
        // An earlier condition gave the values this one starts from
        public bool IsReachedTaken { get; set; }
        public List<string> Lines { get { return _lines; } }
    }
}
