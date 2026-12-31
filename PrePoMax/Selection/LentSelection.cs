// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;

namespace PrePoMax
{
    internal class LentSelection
    {
        // Properties                                                                                                   
        public Selection Selection { get; private set; }
        public Selection SelectionBeforeNewPick { get; private set; }
        public int NodeCountAfterNewPick { get; private set; }
        public vtkSelectBy SelectBy { get; private set; }
        public double SelectAngle { get; private set; }
        public bool QuerySelection { get; private set; }


        // Constructors                                                                                                 
        public LentSelection(Selection selection, Selection selectionBeforeNewPick, int nodeCountAfterNewPick,
                             vtkSelectBy selectBy, double selectAngle, bool querySelection)
        {
            Selection = selection;
            SelectionBeforeNewPick = selectionBeforeNewPick;
            NodeCountAfterNewPick = nodeCountAfterNewPick;
            SelectBy = selectBy;
            SelectAngle = selectAngle;
            QuerySelection = querySelection;
        }
    }
}
