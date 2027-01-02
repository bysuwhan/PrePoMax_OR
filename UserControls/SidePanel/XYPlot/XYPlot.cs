// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace UserControls
{
    public partial class XYPlot : UserControl
    {
        // Variables                                                                                                                

        private static readonly Color[] _curveColors = new Color[]
        {
            Color.FromArgb(31, 119, 180), Color.FromArgb(214, 39, 40),
            Color.FromArgb(44, 160, 44), Color.FromArgb(255, 127, 14),
            Color.FromArgb(148, 103, 189), Color.FromArgb(23, 190, 207),
            Color.FromArgb(140, 86, 75), Color.FromArgb(227, 119, 194)
        };
        private const float _curveWidth = 2;
        private const float _selectedCurveWidthIncrement = 2;
        private const int _dimmedCurveAlpha = 60;
        private const double _curveHitTolerance = 8;
        private const bool _defaultShowPointSymbols = true;
        private const float _defaultFontSize = 12;
        private const string _defaultFontFamily = "Segoe UI";
        private const float _pointSymbolSize = 6;
        private int _maxCurveCount;
        private bool _showPointSymbols;
        private float _fontSize;
        private string _fontFamily;
        private bool _closeButtonEnabled;
        private List<XYPlotCurve> _curves;
        private XYPlotCurve _selectedCurve;
        private bool _highlighted;
        private Color _borderColor;
        private Color _highlightColor;


        // Properties                                                                                                               
        public XYPlotCurve[] Curves { get { return _curves.ToArray(); } }
        public int CurveCount { get { return _curves.Count; } }
        public int MaxCurveCount
        {
            get { return _maxCurveCount; }
            set { _maxCurveCount = value < 1 ? 1 : value; }
        }
        public XYPlotCurve SelectedCurve { get { return _selectedCurve; } set { SelectCurve(value); } }
        public bool ShowPointSymbols
        {
            get { return _showPointSymbols; }
            set
            {
                if (value == _showPointSymbols) return;
                _showPointSymbols = value;
                UpdateCurveStyles();
                plotView.Refresh();
            }
        }
        public string XAxisTitle
        {
            get { return plotView.XAxis.Title; }
            set { plotView.XAxis.Title = value; }
        }
        public string YAxisTitle
        {
            get { return plotView.YAxis.Title; }
            set { plotView.YAxis.Title = value; }
        }
        public bool Highlighted
        {
            get { return _highlighted; }
            set
            {
                if (value == _highlighted) return;
                _highlighted = value;
                Invalidate();
            }
        }
        public Color BorderColor { get { return _borderColor; } set { _borderColor = value; Invalidate(); } }
        public Color HighlightColor { get { return _highlightColor; } set { _highlightColor = value; Invalidate(); } }
        public bool CloseButtonEnabled
        {
            get { return _closeButtonEnabled; }
            set
            {
                _closeButtonEnabled = value;
                UpdateCloseButtonVisibility();
            }
        }


        // Events                                                                                                                   
        public event Action<XYPlot> CloseButtonPressedEvent;
        public event Action<XYPlot> SelectedEvent;
        public event Action<XYPlot> PlotChangedEvent;
        public event Action<XYPlot> CurveSelectedEvent;


        // Constructors                                                                                                             
        public XYPlot()
        {
            DoubleBuffered = true;
            //
            InitializeComponent();
            //
            SetStyle(ControlStyles.ResizeRedraw, true);
            //
            _closeButtonEnabled = true;
            _maxCurveCount = 10;
            _showPointSymbols = _defaultShowPointSymbols;
            _fontSize = _defaultFontSize;
            _fontFamily = _defaultFontFamily;
            _curves = new List<XYPlotCurve>();
            _selectedCurve = null;
            _highlighted = false;
            _borderColor = SystemColors.ControlDark;
            _highlightColor = SystemColors.Highlight;
            //
            XAxisTitle = XYPlotSettings.DefaultXAxisTitle;
            YAxisTitle = XYPlotSettings.DefaultYAxisTitle;
            plotView.SetFont(_fontFamily, _fontSize);
            ToolStripManager.Merge(cmsCurves, plotView.PlotMenu);
            //
            panPlot.MouseDown += Child_MouseDown;
            plotView.MouseDown += PlotView_MouseDown;
            plotView.DoubleClick += PlotView_DoubleClick;
            plotView.PlotMenuOpening += PlotView_PlotMenuOpening;
            //
            MouseEnter += Child_MouseEnter;
            MouseLeave += Child_MouseLeave;
            panPlot.MouseEnter += Child_MouseEnter;
            panPlot.MouseLeave += Child_MouseLeave;
            plotView.MouseEnter += Child_MouseEnter;
            plotView.MouseLeave += Child_MouseLeave;
        }


        // Event handlers                                                                                                           
        private void Child_MouseDown(object sender, MouseEventArgs e)
        {
            try
            {
                SelectedEvent?.Invoke(this);
            }
            catch
            {
            }
        }
        private void PlotView_MouseDown(object sender, MouseEventArgs e)
        {
            try
            {
                SelectedEvent?.Invoke(this);
                //
                plotView.Focus();
                SelectCurve(GetCurveAtPoint(e.Location));
            }
            catch
            {
            }
        }
        private void PlotView_DoubleClick(object sender, EventArgs e)
        {
            try
            {
                XYPlotCurve curve = GetCurveAtPoint(((MouseEventArgs)e).Location);
                if (curve != null) EditCurve(curve);
                else EditPlot();
            }
            catch (Exception ex)
            {
                ExceptionTools.Show(this, ex);
            }
        }
        private void Child_MouseEnter(object sender, EventArgs e)
        {
            UpdateCloseButtonVisibility();
        }
        private void Child_MouseLeave(object sender, EventArgs e)
        {
            UpdateCloseButtonVisibility();
        }
        private void btnClose_MouseEnter(object sender, EventArgs e)
        {
            try
            {
                FormDpiScaler.SetButtonImage(btnClose, Properties.Resources.Close_White);
            }
            catch
            {
            }
        }
        private void btnClose_MouseLeave(object sender, EventArgs e)
        {
            try
            {
                FormDpiScaler.SetButtonImage(btnClose, Properties.Resources.Close);
                UpdateCloseButtonVisibility();
            }
            catch
            {
            }
        }
        private void PlotView_PlotMenuOpening(Point location)
        {
            try
            {
                SelectedEvent?.Invoke(this);
                //
                XYPlotCurve curve = GetCurveAtPoint(location);
                tsmiDeleteCurve.Tag = curve;
                tsmiDeleteCurve.Enabled = curve != null;
                tsmiDeleteAllCurves.Enabled = _curves.Count > 0;
            }
            catch
            {
            }
        }
        private void DeleteCurve_Click(object sender, EventArgs e)
        {
            try
            {
                RemoveCurve(((ToolStripMenuItem)sender).Tag as XYPlotCurve);
            }
            catch
            {
            }
        }
        private void DeleteAllCurves_Click(object sender, EventArgs e)
        {
            try
            {
                RemoveAllCurves();
            }
            catch
            {
            }
        }
        private void ResetSettings_Click(object sender, EventArgs e)
        {
            try
            {
                ResetSettings();
            }
            catch (Exception ex)
            {
                ExceptionTools.Show(this, ex);
            }
        }
        private void ResetAll_Click(object sender, EventArgs e)
        {
            try
            {
                ResetAll();
            }
            catch (Exception ex)
            {
                ExceptionTools.Show(this, ex);
            }
        }
        private void btnClose_Click(object sender, EventArgs e)
        {
            try
            {
                CloseButtonPressedEvent?.Invoke(this);
            }
            catch
            {
            }
        }


        // Methods                                                                                                                  
        private void UpdateCloseButtonVisibility()
        {
            if (!IsHandleCreated) return;
            //
            bool visible = _closeButtonEnabled && ClientRectangle.Contains(PointToClient(MousePosition));
            if (visible == btnClose.Visible) return;
            //
            if (!visible) FormDpiScaler.SetButtonImage(btnClose, Properties.Resources.Close);
            btnClose.Visible = visible;
        }
        public bool AddCurve(string curveName, double[] xValues, double[] yValues)
        {
            if (_curves.Count >= _maxCurveCount) return false;
            //
            XYPlotCurveSettings settings = new XYPlotCurveSettings();
            settings.Name = curveName;
            settings.Color = _curveColors[_curves.Count % _curveColors.Length];
            settings.LineWidth = _curveWidth;
            //
            XYPlotCurve curve = new XYPlotCurve(xValues, yValues, settings);
            curve.PlotCurve = new PlotCurve(GetSingleLineName(curveName), xValues, yValues, GetDrawnColor(settings.Color));
            curve.PlotCurve.ScaledToDpi = false;
            plotView.AddCurve(curve.PlotCurve);
            _curves.Add(curve);
            //
            UpdateCurveStyles();
            //
            plotView.PlotLegend.Visible = true;
            plotView.UpdateAutoLimits();
            //
            plotView.Refresh();
            //
            PlotChangedEvent?.Invoke(this);
            return true;
        }
        public XYPlotState CaptureState()
        {
            XYPlotState state = new XYPlotState();
            state.Settings = GetPlotSettings();
            //
            foreach (XYPlotCurve curve in _curves)
            {
                XYPlotCurveState curveState = new XYPlotCurveState();
                curveState.XValues = (double[])curve.XValues.Clone();
                curveState.YValues = (double[])curve.YValues.Clone();
                curveState.Settings = new XYPlotCurveSettings(curve.Settings);
                state.Curves.Add(curveState);
            }
            state.SelectedCurveIndex = _selectedCurve == null ? -1 : _curves.IndexOf(_selectedCurve);
            return state;
        }
        public bool RestoreState(XYPlotState state)
        {
            if (state == null) return true;
            //
            bool allCurvesRestored = true;
            Clear();
            foreach (XYPlotCurveState curveState in state.Curves)
            {
                if (curveState == null) continue;
                //
                int count = Math.Min(curveState.XValues.Length, curveState.YValues.Length);
                double[] xValues = new double[count];
                double[] yValues = new double[count];
                Array.Copy(curveState.XValues, xValues, count);
                Array.Copy(curveState.YValues, yValues, count);
                //
                if (!AddCurve(curveState.Settings.Name, xValues, yValues))
                {
                    allCurvesRestored = false;
                    break;
                }
                ApplyCurveSettings(_curves[_curves.Count - 1], curveState.Settings);
            }
            //
            ApplyPlotSettings(state.Settings);
            if (state.SelectedCurveIndex >= 0 && state.SelectedCurveIndex < _curves.Count)
                SelectCurve(_curves[state.SelectedCurveIndex]);
            else SelectCurve(null);
            return allCurvesRestored;
        }
        private void SelectCurve(XYPlotCurve curve)
        {
            if (curve != null && !_curves.Contains(curve)) return;
            if (curve == _selectedCurve) return;
            //
            _selectedCurve = curve;
            //
            UpdateCurveStyles();
            //
            plotView.Refresh();
            //
            CurveSelectedEvent?.Invoke(this);
        }
        // The settings keep a color that does not depend on the theme, so a file saved in one theme opens right in
        // the other. A built-in color follows the theme when it is drawn; a color the user picked is drawn as it is
        private static Color GetDrawnColor(Color color)
        {
            if (color.ToArgb() == Color.Black.ToArgb()) return DarkTheme.DefaultCurveColor(Color.Black);
            foreach (Color curveColor in _curveColors)
            {
                if (curveColor.ToArgb() == color.ToArgb()) return DarkTheme.DefaultCurveColor(curveColor);
            }
            return color;
        }
        internal void RefreshCurveColors()
        {
            UpdateCurveStyles();
        }
        private void UpdateCurveStyles()
        {
            bool selected;
            int alpha;
            PlotCurve plotCurve;
            XYPlotCurveSettings settings;
            foreach (XYPlotCurve curve in _curves)
            {
                plotCurve = curve.PlotCurve;
                settings = curve.Settings;
                selected = curve == _selectedCurve;
                alpha = _selectedCurve == null || selected ? 255 : _dimmedCurveAlpha;
                //
                plotCurve.Visible = settings.Visible;
                plotCurve.LineWidth = selected ? settings.LineWidth + _selectedCurveWidthIncrement : settings.LineWidth;
                plotCurve.DashStyle = settings.GetDashStyle();
                plotCurve.Color = Color.FromArgb(alpha, GetDrawnColor(settings.Color));
                plotCurve.SymbolSize = _showPointSymbols ? _pointSymbolSize : 0;
                plotCurve.BoldName = selected;
            }
            plotView.UpdateCurveStyles();
        }
        private string GetSingleLineName(string name)
        {
            if (name == null) return "";
            return name.Replace(Environment.NewLine, " ").Replace("\n", " ").Replace("\r", " ");
        }
        public void EditCurve(XYPlotCurve curve)
        {
            if (curve == null || !_curves.Contains(curve)) return;
            //
            XYPlotCurveSettings originalSettings = new XYPlotCurveSettings(curve.Settings);
            XYPlotCurveSettings editedSettings = new XYPlotCurveSettings(originalSettings);
            //
            using (FrmXYPlotSettings frmSettings = new FrmXYPlotSettings())
            {
                if (frmSettings.ShowSettings(this, editedSettings, "Curve Settings",
                                             () => ApplyCurveSettings(curve, editedSettings)) != DialogResult.OK)
                {
                    ApplyCurveSettings(curve, originalSettings);
                }
            }
        }
        private void ApplyCurveSettings(XYPlotCurve curve, XYPlotCurveSettings settings)
        {
            curve.Settings.CopyFrom(settings);
            curve.PlotCurve.Name = GetSingleLineName(curve.Name);
            //
            UpdateCurveStyles();
            plotView.UpdateAutoLimits();
            plotView.Refresh();
            //
            PlotChangedEvent?.Invoke(this);
        }
        public void EditPlot()
        {
            XYPlotSettings originalSettings = GetPlotSettings();
            XYPlotSettings editedSettings = new XYPlotSettings(originalSettings);
            //
            using (FrmXYPlotSettings frmSettings = new FrmXYPlotSettings())
            {
                if (frmSettings.ShowSettings(this, editedSettings, "Plot Settings",
                                             () => ApplyPlotSettings(editedSettings)) != DialogResult.OK)
                {
                    ApplyPlotSettings(originalSettings);
                }
            }
        }
        private XYPlotSettings GetPlotSettings()
        {
            XYPlotSettings settings = new XYPlotSettings();
            settings.XAxisTitle = plotView.XAxis.Title;
            settings.XAxisAutoScale = plotView.XAxis.IsAuto;
            settings.XAxisMin = plotView.XAxis.Min;
            settings.XAxisMax = plotView.XAxis.Max;
            settings.YAxisTitle = plotView.YAxis.Title;
            settings.YAxisAutoScale = plotView.YAxis.IsAuto;
            settings.YAxisMin = plotView.YAxis.Min;
            settings.YAxisMax = plotView.YAxis.Max;
            settings.ShowLegend = plotView.PlotLegend.Visible;
            settings.LegendPosition = plotView.PlotLegend.Position;
            settings.ShowPointSymbols = _showPointSymbols;
            settings.SetFontFamilyName(_fontFamily);
            settings.FontSize = _fontSize;
            //
            return settings;
        }
        private XYPlotSettings GetDefaultPlotSettings()
        {
            XYPlotSettings settings = new XYPlotSettings();
            settings.ShowPointSymbols = _defaultShowPointSymbols;
            settings.FontSize = _defaultFontSize;
            return settings;
        }
        public void ResetSettings()
        {
            plotView.ClearViewHistory();
            //
            bool curveSelectionChanged = _selectedCurve != null;
            _selectedCurve = null;
            //
            for (int i = 0; i < _curves.Count; i++)
            {
                XYPlotCurveSettings curveSettings = _curves[i].Settings;
                string curveName = curveSettings.Name;
                //
                curveSettings.CopyFrom(new XYPlotCurveSettings());
                curveSettings.Name = curveName;
                curveSettings.Color = _curveColors[i % _curveColors.Length];
                curveSettings.LineWidth = _curveWidth;
                _curves[i].PlotCurve.Name = GetSingleLineName(curveSettings.Name);
            }
            // Apply once so the plot emits a single changed event
            ApplyPlotSettings(GetDefaultPlotSettings());
            if (curveSelectionChanged) CurveSelectedEvent?.Invoke(this);
        }
        public void ResetAll()
        {
            bool curveSelectionChanged = _selectedCurve != null;
            //
            _curves.Clear();
            plotView.ClearCurves();
            _selectedCurve = null;
            //
            ResetSettings();
            if (curveSelectionChanged) CurveSelectedEvent?.Invoke(this);
        }
        private void ApplyPlotSettings(XYPlotSettings settings)
        {
            plotView.XAxis.Title = settings.XAxisTitle;
            plotView.YAxis.Title = settings.YAxisTitle;
            plotView.PlotLegend.Visible = settings.ShowLegend;
            plotView.PlotLegend.Position = settings.LegendPosition;
            _showPointSymbols = settings.ShowPointSymbols;
            _fontFamily = settings.GetFontFamilyName();
            _fontSize = settings.FontSize;
            //
            plotView.SetFont(_fontFamily, _fontSize);
            UpdateCurveStyles();
            //
            if (settings.XAxisAutoScale) plotView.XAxis.ResetToAuto();
            else plotView.XAxis.SetManualLimits(settings.XAxisMin, settings.XAxisMax);
            if (settings.YAxisAutoScale) plotView.YAxis.ResetToAuto();
            else plotView.YAxis.SetManualLimits(settings.YAxisMin, settings.YAxisMax);
            plotView.UpdateAutoLimits();
            //
            plotView.Refresh();
            //
            PlotChangedEvent?.Invoke(this);
        }
        private XYPlotCurve GetCurveAtPoint(Point mousePt)
        {
            PlotCurve legendCurve = plotView.PlotLegend.GetCurveAtPoint(mousePt.X, mousePt.Y);
            if (legendCurve != null) return _curves.Find(curve => curve.PlotCurve == legendCurve);
            else return GetNearestCurveToPoint(mousePt);
        }
        private XYPlotCurve GetNearestCurveToPoint(Point mousePt)
        {
            if (!plotView.IsInsideAxes(mousePt)) return null;
            //
            PointF current;
            PointF previous = PointF.Empty;
            bool previousValid;
            double distance;
            double minDistance = _curveHitTolerance * DeviceDpi / 96;
            XYPlotCurve nearestCurve = null;
            foreach (XYPlotCurve curve in _curves)
            {
                if (!curve.Settings.Visible) continue;
                //
                previousValid = false;
                for (int i = 0; i < curve.Count; i++)
                {
                    current = plotView.GetPointLocation(curve.PlotCurve, i);
                    if (float.IsNaN(current.X))
                    {
                        previousValid = false;
                        continue;
                    }
                    //
                    if (previousValid) distance = GetDistanceToSegment(mousePt, previous, current);
                    else distance = GetDistanceToPoint(mousePt, current);
                    //
                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        nearestCurve = curve;
                    }
                    //
                    previous = current;
                    previousValid = true;
                }
            }
            return nearestCurve;
        }
        private double GetDistanceToPoint(PointF point1, PointF point2)
        {
            double dx = point1.X - point2.X;
            double dy = point1.Y - point2.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
        private double GetDistanceToSegment(PointF point, PointF start, PointF end)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double lengthSquare = dx * dx + dy * dy;
            if (lengthSquare <= 0) return GetDistanceToPoint(point, start);
            //
            double t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquare;
            if (t < 0) t = 0;
            else if (t > 1) t = 1;
            //
            return GetDistanceToPoint(point, new PointF((float)(start.X + t * dx), (float)(start.Y + t * dy)));
        }
        public void RemoveCurve(XYPlotCurve curve)
        {
            if (curve == null || !_curves.Remove(curve)) return;
            //
            plotView.RemoveCurve(curve.PlotCurve);
            //
            UpdateAfterCurvesChanged();
        }
        public void RemoveAllCurves()
        {
            if (_curves.Count == 0) return;
            //
            _curves.Clear();
            plotView.ClearCurves();
            //
            UpdateAfterCurvesChanged();
        }
        private void UpdateAfterCurvesChanged()
        {
            if (_selectedCurve != null && !_curves.Contains(_selectedCurve)) _selectedCurve = null;
            //
            UpdateCurveStyles();
            //
            if (_curves.Count == 0)
            {
                plotView.PlotLegend.Visible = false;
                XAxisTitle = XYPlotSettings.DefaultXAxisTitle;
                YAxisTitle = XYPlotSettings.DefaultYAxisTitle;
            }
            plotView.UpdateAutoLimits();
            //
            plotView.Refresh();
            //
            PlotChangedEvent?.Invoke(this);
        }
        public void UpdateDesign()
        {
            plotView.Refresh();
        }
        public void SaveAsImage()
        {
            plotView.SaveImageAs();
        }
        public void Clear()
        {
            _curves.Clear();
            plotView.ClearCurves();
            //
            UpdateAfterCurvesChanged();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Delete && _selectedCurve != null)
            {
                RemoveCurve(_selectedCurve);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            //
            using (Pen pen = new Pen(_highlighted ? _highlightColor : _borderColor, 2))
            {
                e.Graphics.DrawRectangle(pen, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
            }
        }
    }
}
