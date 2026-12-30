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
using CaeResults;
using PrePoMax.Commands;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PrePoMax
{
    // An undo or a regeneration that cannot read its files leaves the model and the history position as they were
    public partial class Controller
    {
        // Variables                                                                                                                
        private const string _regenerationRefusal = "The history was not regenerated.";
        private ReplayedState _stateBeforeReplay;


        // Methods                                                                                                                  
        // A damaged geometry file is reported when it is imported and adds nothing, which a replay must not take for done
        internal bool HadPartsBeforeReplay
        {
            get
            {
                if (_stateBeforeReplay != null)
                    return _stateBeforeReplay.Model.Geometry != null && _stateBeforeReplay.Model.Geometry.Parts.Count > 0;
                return _shapesBeforeRegeneration != null &&
                       _shapesBeforeRegeneration[ViewGeometryModelResults.Geometry].Count > 0;
            }
        }
        internal bool IsStateHeldForReplay { get { return _stateBeforeReplay != null; } }
        internal int NumOfParts
        {
            get
            {
                return (_model.Geometry == null ? 0 : _model.Geometry.Parts.Count) +
                       (_model.Mesh == null ? 0 : _model.Mesh.Parts.Count);
            }
        }
        private void RefuseReplayWithoutFiles(RegenerateTypeEnum regenerateType, bool fromLastSave, string refusal)
        {
            string[] unreadableFiles = _commands.GetUnreadableInputFiles(regenerateType, fromLastSave);
            if (unreadableFiles.Length > 0) throw new CaeException(GetReplayRefusal(refusal, unreadableFiles));
        }
        private static string GetReplayRefusal(string refusal, IEnumerable<string> unreadableFiles)
        {
            return refusal + " The model is built again from the files it was made of, and these cannot be read:" +
                   Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, unreadableFiles) +
                   Environment.NewLine + Environment.NewLine + "The model was not changed. Put the files back" +
                   " or use Edit - Regenerate History Using Other Files.";
        }
        private void HoldStateBeforeReplay()
        {
            _stateBeforeReplay = new ReplayedState();
            _stateBeforeReplay.Model = _model;
            _stateBeforeReplay.AllResults = _allResults;
            _stateBeforeReplay.Jobs = _jobs;
            _stateBeforeReplay.Annotations = _annotations;
            _annotations = new AnnotationContainer(_annotations.DeepClone(), this);
            _stateBeforeReplay.View = _currentView;
            _stateBeforeReplay.OpenedFileName = OpenedFileName;
            _stateBeforeReplay.ModelChanged = _modelChanged;
            _stateBeforeReplay.DefaultMeshTypesDisabled = _defaultMeshTypesDisabled;
        }
        // The exploded view moves the nodes, and what it moved them by is cleared with the model
        private void RemoveExplodedViewOfHeldModel()
        {
            if (_stateBeforeReplay == null || !ReferenceEquals(_model, _stateBeforeReplay.Model)) return;
            //
            if (_model.Geometry != null && _explodedViews.IsGeometryExplodedViewActive()) _model.Geometry.RemoveExplodedView();
            if (_model.Mesh != null && _explodedViews.IsModelExplodedViewActive()) _model.Mesh.RemoveExplodedView();
        }
        private void RemoveExplodedViewOfHeldResults()
        {
            if (_stateBeforeReplay == null || !ReferenceEquals(_allResults, _stateBeforeReplay.AllResults)) return;
            //
            foreach (var resultName in _allResults.GetResultNames())
            {
                if (!_explodedViews.IsResultExplodedViewActive(resultName)) continue;
                FeResults result = _allResults.GetResult(resultName);
                if (result != null && result.Mesh != null) result.Mesh.RemoveExplodedView();
            }
        }
        // The held collections stay as they are, and the replay fills new ones
        private void ClearJobs()
        {
            if (_stateBeforeReplay != null && ReferenceEquals(_jobs, _stateBeforeReplay.Jobs))
                _jobs = new CaeGlobals.OrderedDictionary<string, AnalysisJob>("Analysis Jobs", StringComparer.OrdinalIgnoreCase);
            else _jobs.Clear();
        }
        private void ClearAllResults()
        {
            if (_stateBeforeReplay != null && ReferenceEquals(_allResults, _stateBeforeReplay.AllResults))
                _allResults = new ResultsCollection();
            else _allResults.Clear();
        }
        private void PutBackStateBeforeReplay()
        {
            ReplayedState state = _stateBeforeReplay;
            //
            _form.Open("", (fileName, parameters) =>
            {
                // Held until here, so the clearing leaves the held jobs and results as they are
                Clear();
                _stateBeforeReplay = null;
                //
                _model = state.Model;
                _annotations = state.Annotations;
                _allResults = state.AllResults;
                _jobs = state.Jobs;
                OpenedFileName = state.OpenedFileName;
                _defaultMeshTypesDisabled = state.DefaultMeshTypesDisabled;
                _currentView = state.View;
                ForgetRegionsBeforeRegeneration();
                _checkMovedPicks = false;
                //
                if (_currentView == ViewGeometryModelResults.Results) _allResults.CurrentResult.UnitSystem.SetConverterUnits();
                else _model.UnitSystem.SetConverterUnits();
                UpdateNCalcParameters(false);
                UpdateTreeInOneStep(() =>
                {
                    _form.SetCurrentView(_currentView);
                    _form.RegenerateTree(false);
                });
                _form.UpdateUserViewsThreadSafe(_model.UserViews.Keys.ToArray());
            }, false);
            //
            _modelChanged = state.ModelChanged;
        }
        private bool PutBackStateOfFailedReplay(out string[] unreadableFiles)
        {
            unreadableFiles = _commands.UnreadInputFiles;
            _commands.ForgetUnreadInputFiles();
            if (_stateBeforeReplay == null || unreadableFiles.Length == 0) return false;
            //
            PutBackStateBeforeReplay();
            return true;
        }
    }
}
