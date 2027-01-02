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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using CaeGlobals;
using CaeModel;

namespace UserControls
{
    // The stress against the stretch of the material in the uniaxial, equibiaxial and pure shear test, in which the free
    // directions contract until their stress vanishes. The part of a curve past a stability limit, where the stress no
    // longer grows with the stretch, is dashed
    public partial class FrmHyperelasticPlot : DpiScaledForm
    {
        // Variables
        private const int _pointCount = 400;
        private static readonly Color[] _colors = new Color[] { Color.Red, Color.Green, Color.Blue, Color.Orange,
                                                                Color.Violet, Color.Black, Color.Brown, Color.Teal,
                                                                Color.Gray };
        private static readonly HyperelasticTestMode[] _allModes = new HyperelasticTestMode[]
        {
            HyperelasticTestMode.Uniaxial,
            HyperelasticTestMode.Equibiaxial,
            HyperelasticTestMode.PureShear
        };
        private Hyperelastic _hyperelastic;
        private bool _temperatureDependent;
        private string _stressUnit;
        private string _temperatureUnit;
        private string _message;


        // Constructors
        public FrmHyperelasticPlot()
        {
            InitializeComponent();
            UserControls.FormDpiScaler.Attach(this);
            plotView.SetFont("Arial", 14);
            plotView.PlotLegend.ShowBorder = true;
            //
            _stressUnit = "";
            _temperatureUnit = "";
            cbTest.SelectedIndex = 0;
            cbStress.SelectedIndex = 0;
        }


        // Event handlers
        private void Settings_Changed(object sender, EventArgs e)
        {
            PlotCurves();
        }
        private void btnClose_Click(object sender, EventArgs e)
        {
            Hide();
        }
        private void FrmHyperelasticPlot_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }
        private void FrmHyperelasticPlot_VisibleChanged(object sender, EventArgs e)
        {
            if (Visible) ResetSizeAndLocation();
        }


        // Methods
        public void SetMaterial(Hyperelastic hyperelastic, bool temperatureDependent, string stressUnit,
                                string temperatureUnit)
        {
            _hyperelastic = hyperelastic;
            _temperatureDependent = temperatureDependent;
            _stressUnit = stressUnit ?? "";
            _temperatureUnit = temperatureUnit ?? "";
            _message = null;
            //
            PlotCurves();
        }
        public void SetMessage(string message)
        {
            _hyperelastic = null;
            _message = message;
            //
            PlotCurves();
        }
        private void ResetSizeAndLocation()
        {
            if (Owner == null) return;
            //
            Rectangle area = Screen.FromControl(Owner).WorkingArea;
            bool placeRight = Owner.Left + Owner.Width / 2 < area.Left + area.Width / 2;
            int freeWidth = placeRight ? area.Right - Owner.Right + 12 : Owner.Left + 12 - area.Left;
            Height = Math.Max(Owner.Height, MinimumSize.Height);
            Width = Math.Min((int)(Height * 4.0 / 3.0), Math.Max(freeWidth, MinimumSize.Width));
            this.SetLocationInsideWorkingArea(new Point(placeRight ? Owner.Right - 12 : Owner.Left - Width + 12, Owner.Top));
        }
        private void PlotCurves()
        {
            plotView.ClearCurves();
            string message = _message;
            if (_hyperelastic != null && cbTest.SelectedIndex >= 0 && cbStress.SelectedIndex >= 0)
            {
                try
                {
                    AddCurves();
                }
                catch (Exception ex)
                {
                    plotView.ClearCurves();
                    message = ex.Message;
                }
            }
            plotView.SetMessage(message);
            //
            string stressName = cbStress.SelectedIndex == 1 ? "True stress" : "Nominal stress";
            plotView.XAxis.Title = "Stretch λ";
            plotView.YAxis.Title = stressName + (_stressUnit.Length > 0 ? " [" + _stressUnit + "]" : "");
            plotView.UpdateAutoLimits();
            plotView.Refresh();
        }
        private void AddCurves()
        {
            double minStretch = (double)nudStretchFrom.Value;
            double maxStretch = (double)nudStretchTo.Value;
            bool trueStress = cbStress.SelectedIndex == 1;
            HyperelasticTestMode[] modes = cbTest.SelectedIndex == 0 ? _allModes :
                                           new HyperelasticTestMode[] { _allModes[cbTest.SelectedIndex - 1] };
            int rowCount = _temperatureDependent ? _hyperelastic.CoefficientsTemp.Length : 1;
            int curveId = 0;
            for (int rowId = 0; rowId < rowCount; rowId++)
            {
                foreach (HyperelasticTestMode mode in modes)
                {
                    double compressionLimit;
                    double tensionLimit;
                    _hyperelastic.GetStabilityLimits(mode, rowId, minStretch, maxStretch, out compressionLimit,
                                                     out tensionLimit);
                    List<double[]> compressionUnstable = new List<double[]>();
                    List<double[]> stable = new List<double[]>();
                    List<double[]> tensionUnstable = new List<double[]>();
                    double[] stretches = GetStretches(minStretch, maxStretch, compressionLimit, tensionLimit).ToArray();
                    double[] stresses = _hyperelastic.GetTestStresses(mode, stretches, rowId, trueStress);
                    for (int i = 0; i < stretches.Length; i++)
                    {
                        double stretch = stretches[i];
                        double stress = stresses[i];
                        if (double.IsNaN(stress) || double.IsInfinity(stress)) continue;
                        //
                        if (!double.IsNaN(compressionLimit) && stretch <= compressionLimit)
                            compressionUnstable.Add(new double[] { stretch, stress });
                        if (!double.IsNaN(tensionLimit) && stretch >= tensionLimit)
                            tensionUnstable.Add(new double[] { stretch, stress });
                        if ((double.IsNaN(compressionLimit) || stretch >= compressionLimit) &&
                            (double.IsNaN(tensionLimit) || stretch <= tensionLimit))
                            stable.Add(new double[] { stretch, stress });
                    }
                    Color color = DarkTheme.DefaultCurveColor(_colors[curveId++ % _colors.Length]);
                    AddCurve(GetCurveName(mode, rowId, compressionLimit, tensionLimit), stable, color, false);
                    AddCurve("", compressionUnstable, color, true);
                    AddCurve("", tensionUnstable, color, true);
                }
            }
        }
        private static List<double> GetStretches(double minStretch, double maxStretch, double compressionLimit,
                                                 double tensionLimit)
        {
            List<double> stretches = new List<double>();
            for (int i = 0; i < _pointCount; i++)
                stretches.Add(minStretch + (maxStretch - minStretch) * i / (_pointCount - 1));
            stretches.Add(1);
            if (!double.IsNaN(compressionLimit)) stretches.Add(compressionLimit);
            if (!double.IsNaN(tensionLimit)) stretches.Add(tensionLimit);
            stretches.Sort();
            //
            return stretches;
        }
        private void AddCurve(string name, List<double[]> points, Color color, bool unstable)
        {
            if (points.Count < 2) return;
            //
            double[] stretches = new double[points.Count];
            double[] stresses = new double[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                stretches[i] = points[i][0];
                stresses[i] = points[i][1];
            }
            PlotCurve curve = new PlotCurve(name, stretches, stresses, color);
            curve.LineWidth = 2;
            if (unstable)
            {
                curve.DashStyle = DashStyle.Dash;
                curve.ShowInLegend = false;
            }
            plotView.AddCurve(curve);
        }
        private string GetCurveName(HyperelasticTestMode mode, int rowId, double compressionLimit, double tensionLimit)
        {
            string name = cbTest.Items[Array.IndexOf(_allModes, mode) + 1].ToString();
            if (_temperatureDependent)
            {
                double temperature = _hyperelastic.CoefficientsTemp[rowId][_hyperelastic.TemperatureId].Value;
                name += ", T = " + temperature.ToString(CultureInfo.CurrentCulture) +
                        (_temperatureUnit.Length > 0 ? " " + _temperatureUnit : "");
            }
            List<string> limits = new List<string>();
            if (!double.IsNaN(compressionLimit)) limits.Add("below λ = " + compressionLimit.ToString("0.###"));
            if (!double.IsNaN(tensionLimit)) limits.Add("above λ = " + tensionLimit.ToString("0.###"));
            if (limits.Count > 0) name += ", unstable " + string.Join(" and ", limits);
            //
            return name;
        }
    }
}
