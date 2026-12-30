// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeJob;
using CaeModel;
using CaeResults;

namespace PrePoMax
{
    /// <summary>
    /// What a replay of the history takes away, kept until the replay has read all its files.
    /// </summary>
    public class ReplayedState
    {
        // Properties                                                                                                               
        public FeModel Model { get; set; }
        public ResultsCollection AllResults { get; set; }
        public CaeGlobals.OrderedDictionary<string, AnalysisJob> Jobs { get; set; }
        public AnnotationContainer Annotations { get; set; }
        public ViewGeometryModelResults View { get; set; }
        public string OpenedFileName { get; set; }
        public bool ModelChanged { get; set; }
        public bool DefaultMeshTypesDisabled { get; set; }
    }
}
