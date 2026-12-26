using CaeGlobals;
using CaeResults;
using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using static CaeGlobals.UiText;

namespace PrePoMax
{
    public partial class FrmMain
    {
        private ToolStripMenuItem _radiossResults;

        internal void EnableRadiossPlayback(bool enabled)
        {
            _vtk.DynamicFrameRenderer = enabled ? DrawRadiossFrame : null;
        }

        private void DrawRadiossFrame(double position)
        {
            var results = _controller.CurrentResult;
            if (results?.Radioss == null) return;
            int increment = Math.Clamp((int)Math.Round(position) + 1, 1, results.Radioss.Count);
            var field = _controller.CurrentFieldData;
            _controller.CurrentFieldData = results.GetFieldData(field.Name, field.Component, 1, increment, true);
            SetStepAndIncrementIds(1, increment);
            _controller.DrawResults(false);
        }

        private void ConfigureRadiossResults()
        {
            _radiossResults = new ToolStripMenuItem(Get("Open OpenRadioss results…"), null, (_, _) =>
            {
                using var dialog = new OpenFileDialog
                {
                    Title = Get("Select an OpenRadioss animation frame"),
                    Filter = "OpenRadioss (A001, A002, …)|*A???;*A????;*A?????|*.*|*.*"
                };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var match = Regex.Match(Path.GetFileName(dialog.FileName), @"^(.+)A([0-9]{3,})$", RegexOptions.IgnoreCase);
                if (!match.Success) { MessageBoxes.ShowError(Get("Select an OpenRadioss animation frame")); return; }
                ShowRadiossAnimation(Path.GetDirectoryName(dialog.FileName), match.Groups[1].Value, dialog.FileName);
            });
            tsmiResults.DropDownItems.Insert(0, _radiossResults);
        }

        private async void ShowRadiossAnimation(string folder, string job, string selected = null)
        {
            try
            {
                string[] files = RadiossAnimation.Files(folder, job);
                if (files.Length == 0) throw new CaeException(Get("No OpenRadioss animation frames found.") + Environment.NewLine + folder);
                int index = selected == null ? files.Length - 1 :
                    Array.FindIndex(files, f => string.Equals(f, selected, StringComparison.OrdinalIgnoreCase));
                await OpenAsync(files[0], (_, _) =>
                {
                    var results = FeResults.ReadRadioss(files, _controller.Model?.UnitSystem);
                    if (results.Radioss.HistoryWarning != null) WriteDataToOutput(results.Radioss.HistoryWarning);
                    _controller.SetResults(results);
                    _controller.CurrentEdgesVisibility = vtkControl.vtkEdgesVisibility.NoEdges;
                    var data = results.GetFirstComponentOfTheFirstFieldAtDefaultIncrement();
                    _controller.CurrentFieldData = results.GetFieldData(data.Name, data.Component, 1, Math.Max(0, index) + 1);
                    InvokeIfRequired(() =>
                    {
                        tscbDeformationVariable.SelectedIndex = 0;
                        SetDeformationType(DeformationScaleFactorTypeEnum.TrueScale);
                    });
                }, false, () =>
                {
                    if (_frmMonitor?.Visible == true) CloseMonitorWindow();
                    SetStandardView("Isometric", false);
                    SetZoomToFit(false);
                    ArrangeVisibleArrowWidgets();
                });
            }
            catch (Exception ex) { ExceptionTools.Show(this, ex); }
        }
    }
}
