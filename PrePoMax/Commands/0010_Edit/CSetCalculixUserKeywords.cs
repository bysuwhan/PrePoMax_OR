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
using PrePoMax;
using CaeModel;
using CaeMesh;
using CaeGlobals;
using PrePoMax.Python.Journal;
using Calculix = FileInOut.Output.Calculix;


namespace PrePoMax.Commands
{
    [PmxType(10039)]
    partial class CSetCalculixUserKeywords : PreprocessCommand
    {
        // Variables                                                                                                                
        [PmxKey(0)] private CaeGlobals.OrderedDictionary<int[], Calculix.CalculixUserKeyword> _userKeywords;


        // Constructor                                                                                                              
        public CSetCalculixUserKeywords(CaeGlobals.OrderedDictionary<int[], Calculix.CalculixUserKeyword> userKeywords)
            : base("Set CalculiX user keywords")
        {
            _userKeywords = userKeywords.DeepClone();
        }


        // Methods                                                                                                                  
        public override bool Execute(Controller receiver)
        {
            receiver.SetCalculixUserKeywords(_userKeywords.DeepClone());
            return true;
        }
        public override void ToPython(PythonJournalWriter writer)
        {
            List<string> pairs = new List<string>();
            foreach (var entry in _userKeywords)
            {
                pairs.Add("(" + PythonValueFormatter.List(entry.Key) + ", " +
                          PythonValueFormatter.Text(entry.Value.Data) + ")");
            }
            writer.Statement(writer.Call("pmx.model.keywords", "replace_user_keywords",
                                         "[" + string.Join(", ", pairs) + "]"));
            writer.CountEmittedCommand();
        }
        public override string GetCommandString()
        {
            return base.GetCommandString() + _userKeywords.Count;
        }
    }
}
