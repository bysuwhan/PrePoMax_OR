// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeJob;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace UserControls
{
    public partial class AnalysisProgressView : UserControl
    {
        // Variables                                                                                                                
        private const string IncrementSizeName = "Increment size";
        private const string IterationCountName = "Iteration count";
        private const string ResidualForceName = "Residual force";
        private const string DisplacementCorrectionName = "Displacement correction";
        private const string ResidualFluxName = "Residual flux";
        private const string TemperatureCorrectionName = "Temperature correction";
        private const string ContactElementCountName = "Contact elements";
        private const string TotalEnergyName = "Total energy";
        private const string InternalEnergyName = "Internal energy";
        private const string KineticEnergyName = "Kinetic energy";
        private const string EnergyReferenceName = "Initial energy + net work";
        private const string ContactEnergyName = "Contact energy";
        private const string FrictionEnergyName = "Friction energy";
        private const string RelativeBalanceName = "Energy balance";
        private const string MassScalingRelativeBalanceName = "Energy balance with mass scaling";
        // Largest span (in decades) of the automatic scale of the percent (log) axis. Convergence data can legitimately span
        // about 19 decades (e.g. 1e2 down to 1e-16)
        private const double MaxConvergenceDecades = 24;
        // Smallest automatic minimum of the percent (log) axis
        private const double MinConvergenceValue = 1e-18;
        //
        private CalculixStatusData _statusData;
        private CalculixConvergenceData _convergenceData;
        private CalculixEnergyData _energyData;
        private string _timeUnit;
        private string _energyUnit;


        // Constructors                                                                                                             
        public AnalysisProgressView()
        {
            _timeUnit = "";
            _energyUnit = "";
            InitializeComponent();
            ConfigureStatusGraph();
            ConfigureConvergenceGraph();
            ConfigureEnergyGraph();
            ClearData();
        }


        // Methods                                                                                                                  
        private void ConfigureStatusGraph()
        {
            ConfigureGraph(_statusGraph);
            UpdateTimeUnitLabels();
            _statusGraph.Y2Axis.Title = "Iterations";
            _statusGraph.Y2Axis.Visible = true;
            _statusGraph.Y2Axis.AlignedTo = _statusGraph.YAxis;
            _statusGraph.XAxis.FixedMin = 0;
            _statusGraph.YAxis.FixedMin = 0;
            _statusGraph.Y2Axis.FixedMin = 0;
            _statusGraph.PointValueNeeded += StatusGraph_PointValueNeeded;
            _statusGraph.DefaultScaleRequested += () => SetStatusData(_statusData);
        }

        private void ConfigureConvergenceGraph()
        {
            ConfigureGraph(_convergenceGraph);
            _convergenceGraph.XAxis.Title = "Cumulative iteration";
            _convergenceGraph.YAxis.Title = "Percent (log)";
            _convergenceGraph.YAxis.IsLogarithmic = true;
            _convergenceGraph.YAxis.LogarithmicStep = 3;
            _convergenceGraph.Y2Axis.Title = "Contact elements";
            _convergenceGraph.Y2Axis.AlignedTo = _convergenceGraph.YAxis;
            _convergenceGraph.XAxis.FixedMin = 1;
            _convergenceGraph.Y2Axis.FixedMin = 0;
            _convergenceGraph.PointValueNeeded += ConvergenceGraph_PointValueNeeded;
            _convergenceGraph.DefaultScaleRequested += () => SetConvergenceData(_convergenceData);
        }

        private void ConfigureEnergyGraph()
        {
            ConfigureGraph(_energyGraph);
            UpdateEnergyUnitLabels();
            _energyGraph.Y2Axis.Title = "Energy balance [%]";
            _energyGraph.XAxis.FixedMin = 0;
            _energyGraph.PointValueNeeded += EnergyGraph_PointValueNeeded;
            _energyGraph.DefaultScaleRequested += () => SetEnergyData(_energyData);
        }

        private void ConfigureGraph(PlotView graph)
        {
            // The labels of the logarithmic axis need the raised minus sign, which Arial does not have
            graph.SetFont("Segoe UI", 12);
            graph.PlotLegend.ShowBorder = true;
            graph.YAxis.ShowMinorTicks = false;
            graph.Y2Axis.ShowMinorTicks = false;
        }

        // The page of a tab that is not shown is outside of the control tree
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            //
            foreach (PlotView graph in new PlotView[] { _statusGraph, _convergenceGraph, _energyGraph })
                graph.UpdateDpi(DeviceDpi);
        }

        public void ClearData()
        {
            _statusData = null;
            _convergenceData = null;
            _energyData = null;
            //
            foreach (PlotView graph in new PlotView[] { _statusGraph, _convergenceGraph, _energyGraph })
            {
                graph.ClearCurves();
                graph.RestoreDefaultScale();
            }
            UpdateDetailTabs();
        }

        public void SetTimeUnit(string timeUnit)
        {
            _timeUnit = timeUnit ?? "";
            UpdateTimeUnitLabels();
            _statusGraph.Refresh();
            _energyGraph.Refresh();
        }

        public void SetEnergyUnit(string energyUnit)
        {
            _energyUnit = energyUnit ?? "";
            UpdateEnergyUnitLabels();
            _energyGraph.Refresh();
        }

        private void UpdateTimeUnitLabels()
        {
            string unit = _timeUnit.Length > 0 ? " [" + _timeUnit + "]" : "";
            _statusGraph.XAxis.Title = "Total analysis time" + unit;
            _statusGraph.YAxis.Title = "Increment size" + unit;
            _energyGraph.XAxis.Title = "Total analysis time" + unit;
        }

        private void UpdateEnergyUnitLabels()
        {
            string unit = _energyUnit.Length > 0 ? " [" + _energyUnit + "]" : "";
            _energyGraph.YAxis.Title = "Energy" + unit;
        }

        public void SetStatusData(CalculixStatusData data)
        {
            _statusData = data;
            _statusGraph.ClearCurves();

            if (data != null && data.Count > 0)
            {
                AddCurve(_statusGraph, IncrementSizeName, data.TotalTimes, data.IncrementTimes, Color.DodgerBlue, false);
                AddCurve(_statusGraph, IterationCountName, data.TotalTimes, data.IterationCounts, Color.DarkOrange, true);
            }

            _statusGraph.UpdateAutoLimits();
            if (data != null && data.Count > 0)
            {
                // Constant values would lie directly on the top border of the plot
                PlotAxis yAxis = _statusGraph.YAxis;
                if (yAxis.MaxAuto) yAxis.SetLimits(yAxis.Min, GetMaximumWithHeadroom(data.IncrementTimes));
                // Snap the iteration (right) axis ticks onto the increment-size (left) axis grid lines
                if (_statusGraph.Y2Axis.IsAuto) _statusGraph.Y2Axis.SetAlignedLimits(GetMaximum(data.IterationCounts));
            }
            _statusGraph.Refresh();
        }

        public void SetConvergenceData(CalculixConvergenceData data)
        {
            _convergenceData = data;
            _convergenceGraph.ClearCurves();
            _convergenceGraph.Y2Axis.Visible = false;

            if (data != null && data.Count > 0)
            {
                AddLogCurve(ResidualForceName, data.RecordNumbers, data.ResidualForces, Color.Red);
                AddLogCurve(DisplacementCorrectionName, data.RecordNumbers, data.DisplacementCorrections, Color.DodgerBlue);
                AddLogCurve(ResidualFluxName, data.RecordNumbers, data.ResidualFluxes, Color.ForestGreen);
                AddLogCurve(TemperatureCorrectionName, data.RecordNumbers, data.TemperatureCorrections, Color.DarkViolet);
                if (ContainsPositiveValue(data.ContactElementCounts))
                {
                    _convergenceGraph.Y2Axis.Visible = true;
                    AddCurve(_convergenceGraph, ContactElementCountName, data.RecordNumbers, data.ContactElementCounts,
                             Color.Black, true);
                }
            }

            _convergenceGraph.UpdateAutoLimits();
            // Keep the auto-scaled percent axis from ballooning down to an ultra-small outlier value
            CapConvergenceYAxisMin();
            // Snap the contact-element (right) axis ticks onto the percent (left) axis grid lines
            if (_convergenceGraph.Y2Axis.Visible && _convergenceGraph.Y2Axis.IsAuto)
                _convergenceGraph.Y2Axis.SetAlignedLimits(GetMaximum(data.ContactElementCounts));
            _convergenceGraph.Refresh();
            UpdateDetailTabs();
        }

        public void SetEnergyData(CalculixEnergyData data)
        {
            _energyData = data;
            _energyGraph.ClearCurves();
            _energyGraph.Y2Axis.Visible = false;
            //
            if (data != null && data.Count > 0)
            {
                AddEnergyCurve(TotalEnergyName, data.TotalTimes, data.TotalEnergies, Color.Black, false);
                AddEnergyCurve(InternalEnergyName, data.TotalTimes, data.InternalEnergies, Color.DodgerBlue, false);
                AddEnergyCurve(KineticEnergyName, data.TotalTimes, data.KineticEnergies, Color.DarkOrange, false);
                PlotCurve referenceCurve = AddEnergyCurve(EnergyReferenceName, data.TotalTimes, GetEnergyReference(data),
                                                          Color.ForestGreen, false);
                if (referenceCurve != null) referenceCurve.DashStyle = DashStyle.Dash;
                if (ContainsNonZeroFiniteValue(data.ContactEnergies))
                    AddEnergyCurve(ContactEnergyName, data.TotalTimes, data.ContactEnergies, Color.MediumVioletRed, false);
                if (ContainsNonZeroFiniteValue(data.FrictionEnergies))
                    AddEnergyCurve(FrictionEnergyName, data.TotalTimes, data.FrictionEnergies, Color.SaddleBrown, false);
                //
                PlotCurve balanceCurve = AddEnergyCurve(RelativeBalanceName, data.TotalTimes, data.RelativeBalances,
                                                        Color.DarkViolet, true);
                PlotCurve massScalingBalanceCurve = AddEnergyCurve(MassScalingRelativeBalanceName, data.TotalTimes,
                                                                   data.MassScalingRelativeBalances, Color.Firebrick,
                                                                   true);
                if (massScalingBalanceCurve != null) massScalingBalanceCurve.DashStyle = DashStyle.Dash;
                _energyGraph.Y2Axis.Visible = balanceCurve != null || massScalingBalanceCurve != null;
                _energyGraph.UpdateCurveStyles();
            }
            //
            _energyGraph.UpdateAutoLimits();
            _energyGraph.Refresh();
            UpdateDetailTabs();
        }

        private PlotCurve AddEnergyCurve(string name, double[] x, double[] y, Color color, bool isY2Axis)
        {
            if (ContainsFiniteValue(y)) return AddCurve(_energyGraph, name, x, y, color, isY2Axis);
            else return null;
        }

        private double[] GetEnergyReference(CalculixEnergyData data)
        {
            double[] reference = new double[data.Count];
            for (int i = 0; i < reference.Length; i++)
            {
                if (!IsFinite(data.InitialEnergies[i])) reference[i] = double.NaN;
                else if (IsFinite(data.NetWorks[i])) reference[i] = data.InitialEnergies[i] + data.NetWorks[i];
                else reference[i] = data.InitialEnergies[i];
            }
            return reference;
        }

        private void UpdateDetailTabs()
        {
            bool hasConvergenceData = _convergenceData != null && _convergenceData.Count > 0;
            bool hasEnergyData = _energyData != null && _energyData.Count > 0;
            TabPage selectedTab = _detailTabControl.SelectedTab;
            //
            _detailTabControl.TabPages.Clear();
            if (!hasConvergenceData && !hasEnergyData)
            {
                _detailTabControl.TabPages.Add(_convergenceTabPage);
            }
            else
            {
                if (hasConvergenceData) _detailTabControl.TabPages.Add(_convergenceTabPage);
                if (hasEnergyData) _detailTabControl.TabPages.Add(_energyTabPage);
            }
            //
            if (selectedTab != null && _detailTabControl.TabPages.Contains(selectedTab))
                _detailTabControl.SelectedTab = selectedTab;
            else if (hasEnergyData && !hasConvergenceData)
                _detailTabControl.SelectedTab = _energyTabPage;
            else if (_detailTabControl.TabPages.Count > 0)
                _detailTabControl.SelectedIndex = 0;
        }

        // The values that are not positive are gaps
        private void AddLogCurve(string name, double[] x, double[] y, Color color)
        {
            if (ContainsPositiveValue(y)) AddCurve(_convergenceGraph, name, x, y, color, false);
        }

        private PlotCurve AddCurve(PlotView graph, string name, double[] x, double[] y, Color color, bool isY2Axis)
        {
            PlotCurve curve = new PlotCurve(name, x, y, DarkTheme.DefaultCurveColor(color));
            curve.LineWidth = 1.5F;
            curve.SymbolSize = 5;
            curve.IsY2Axis = isY2Axis;
            graph.AddCurve(curve);
            return curve;
        }

        private double GetMaximumWithHeadroom(double[] values)
        {
            double maximum = GetMaximum(values);

            if (maximum <= 0) return 1;
            else return 1.1 * maximum;
        }

        // Limits the auto-scaled percent (log) axis so an ultra-small converged value cannot stretch
        // the range past the safe span or below the safe floor. The maximum stays data driven; only the
        // minimum is lifted. Values below the resulting window clip to the bottom of the plot.
        private void CapConvergenceYAxisMin()
        {
            PlotAxis yAxis = _convergenceGraph.YAxis;
            if (!yAxis.MinAuto) return;
            //
            double minimumLimit = Math.Max(MinConvergenceValue, yAxis.Max / Math.Pow(10, MaxConvergenceDecades));
            if (yAxis.Min < minimumLimit && minimumLimit < yAxis.Max) yAxis.SetLimits(minimumLimit, yAxis.Max);
        }

        private double GetMaximum(double[] values)
        {
            double maximum = 0;
            foreach (double value in values)
            {
                if (!double.IsInfinity(value) && !double.IsNaN(value)) maximum = Math.Max(maximum, value);
            }
            return maximum;
        }

        private bool ContainsPositiveValue(double[] values)
        {
            foreach (double value in values)
            {
                if (value > 0 && !double.IsInfinity(value) && !double.IsNaN(value)) return true;
            }
            return false;
        }

        private bool ContainsFiniteValue(double[] values)
        {
            foreach (double value in values)
            {
                if (IsFinite(value)) return true;
            }
            return false;
        }

        private bool ContainsNonZeroFiniteValue(double[] values)
        {
            foreach (double value in values)
            {
                if (IsFinite(value) && value != 0) return true;
            }
            return false;
        }

        private bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private string StatusGraph_PointValueNeeded(PlotCurve curve, int index)
        {
            if (_statusData == null || index < 0 || index >= _statusData.Count) return "";

            double value;
            if (curve.Id == IterationCountName) value = _statusData.IterationCounts[index];
            else value = _statusData.IncrementTimes[index];
            string timeUnit = _timeUnit.Length > 0 ? " " + _timeUnit : "";
            string valueUnit = curve.Id == IterationCountName ? "" : timeUnit;

            return string.Format(CultureInfo.CurrentCulture,
                                 "Step {0}, increment {1}, attempt {2}\nTotal time: {3:G6}{4}\n{5}: {6:G6}{7}",
                                 _statusData.Steps[index], _statusData.Increments[index],
                                 _statusData.Attempts[index], _statusData.TotalTimes[index],
                                 timeUnit, curve.Id, value, valueUnit);
        }

        private string ConvergenceGraph_PointValueNeeded(PlotCurve curve, int index)
        {
            if (_convergenceData == null || index < 0 || index >= _convergenceData.Count) return "";

            double value;
            bool percentage = true;
            if (curve.Id == ContactElementCountName)
            {
                value = _convergenceData.ContactElementCounts[index];
                percentage = false;
            }
            else
            {
                if (curve.Id == ResidualForceName) value = _convergenceData.ResidualForces[index];
                else if (curve.Id == DisplacementCorrectionName)
                    value = _convergenceData.DisplacementCorrections[index];
                else if (curve.Id == ResidualFluxName) value = _convergenceData.ResidualFluxes[index];
                else value = _convergenceData.TemperatureCorrections[index];
            }

            return string.Format(CultureInfo.CurrentCulture,
                                 "Step {0}, increment {1}, attempt {2}, iteration {3}\n{4}: {5:G6}{6}",
                                 _convergenceData.Steps[index], _convergenceData.Increments[index],
                                 _convergenceData.Attempts[index], _convergenceData.Iterations[index],
                                 curve.Id, value, percentage ? "%" : "");
        }

        private string EnergyGraph_PointValueNeeded(PlotCurve curve, int index)
        {
            if (_energyData == null || index < 0 || index >= _energyData.Count) return "";
            //
            double value;
            bool percentage = false;
            if (curve.Id == TotalEnergyName) value = _energyData.TotalEnergies[index];
            else if (curve.Id == InternalEnergyName) value = _energyData.InternalEnergies[index];
            else if (curve.Id == KineticEnergyName) value = _energyData.KineticEnergies[index];
            else if (curve.Id == EnergyReferenceName)
            {
                value = _energyData.InitialEnergies[index];
                if (IsFinite(_energyData.NetWorks[index])) value += _energyData.NetWorks[index];
            }
            else if (curve.Id == ContactEnergyName) value = _energyData.ContactEnergies[index];
            else if (curve.Id == FrictionEnergyName) value = _energyData.FrictionEnergies[index];
            else if (curve.Id == RelativeBalanceName)
            {
                value = _energyData.RelativeBalances[index];
                percentage = true;
            }
            else
            {
                value = _energyData.MassScalingRelativeBalances[index];
                percentage = true;
            }
            //
            string timeUnit = _timeUnit.Length > 0 ? " " + _timeUnit : "";
            string valueUnit = percentage ? "%" : (_energyUnit.Length > 0 ? " " + _energyUnit : "");
            return string.Format(CultureInfo.CurrentCulture,
                                 "Step {0}\nTotal time: {1:G6}{2}\n{3}: {4:G6}{5}",
                                 _energyData.Steps[index], _energyData.TotalTimes[index], timeUnit,
                                 curve.Id, value, valueUnit);
        }
    }
}
