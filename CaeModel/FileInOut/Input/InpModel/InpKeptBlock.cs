// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:


namespace FileInOut.Input
{
    // Data of a boundary condition or load keyword the model has no item for
    internal class InpKeptBlock
    {
        // Variables                                                                                                                
        private readonly string _keyword;
        private readonly string _text;


        // Properties                                                                                                               
        public string Keyword { get { return _keyword; } }
        public string Text { get { return _text; } }
        public bool IsNew { get; set; }
        // The model has the data in the next steps, but its step type does not take them
        public bool IsInOneStep { get; set; }


        // Constructors                                                                                                             
        public InpKeptBlock(string keyword, string text)
        {
            _keyword = keyword;
            _text = text;
            IsNew = true;
        }
    }
}
