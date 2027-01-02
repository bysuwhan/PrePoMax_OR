// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeModel;

namespace FileInOut.Input
{
    // The place of a user keyword in a step before its boundary conditions
    internal class InpBeforeBoundaries
    {
        // Variables                                                                                                                
        private readonly Step _step;


        // Properties                                                                                                               
        public Step Step { get { return _step; } }


        // Constructors                                                                                                             
        public InpBeforeBoundaries(Step step)
        {
            _step = step;
        }
    }
}
