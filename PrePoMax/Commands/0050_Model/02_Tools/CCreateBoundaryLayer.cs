// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeMesh;
using System;

using PrePoMax.Python.Journal;
using CaeGlobals;

namespace PrePoMax.Commands
{
    [PmxType(10078)]
    partial class CCreateBoundaryLayer : PreprocessCommand, ICommandWithSelections
    {
        // Variables
        [PmxKey(0)] private GeometrySelection _geometrySelection;
        [PmxKey(1)] private double _thickness;


        // Constructor
        public CCreateBoundaryLayer(GeometrySelection geometrySelection, double thickness)
            : base("Create boundary layer")
        {
            _geometrySelection = geometrySelection;
            _thickness = thickness;
        }


        // Methods
        public override bool Execute(Controller receiver)
        {
            receiver.CreateBoundaryLayer(_geometrySelection, _thickness);
            return true;
        }
        public Selection[] GetSelections()
        {
            return new Selection[] { _geometrySelection.CreationData };
        }
        public override void ToPython(PythonJournalWriter writer)
        {
            string selection = PythonSelectionEmitter.Emit(writer, _geometrySelection.CreationData);
            writer.Statement(writer.Call("pmx.model.mesh", "generate_boundary_layer", selection,
                                         PythonValueFormatter.Number(_thickness)));
            writer.CountEmittedCommand();
        }
        public override string GetCommandString()
        {
            return base.GetCommandString() + "Thickness: " + _thickness.ToString();
        }
    }
}
