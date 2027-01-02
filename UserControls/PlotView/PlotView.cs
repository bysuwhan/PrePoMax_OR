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
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using ScottPlot;
using ScottPlot.AxisPanels;
using ScottPlot.Plottables;
using ScottPlot.WinForms;

namespace UserControls
{
    // A plot of curves over a common X axis with a left and a right Y axis. Dragging with the left mouse button zooms to a
    // rectangle, with the middle one or with the Ctrl key pans, and the mouse wheel zooms about the center
    public partial class PlotView : FormsPlot
    {
        // Variables                                                                                                                
        private const double _wheelZoomStep = 0.1;
        private const int _minZoomRectangleSize = 4;
        private const int _wheelZoomJoinTime = 1000;
        private const float _pointTolerance = 7;
        private readonly List<PlotCurve> _curves;
        private readonly Stack<PlotViewState> _viewStates;
        private readonly PlotAxis _xAxis;
        private readonly PlotAxis _yAxis;
        private readonly PlotAxis _y2Axis;
        private readonly PlotLegend _plotLegend;
        private readonly HorizontalLine _zeroLine;
        private readonly HorizontalLine _zeroLineY2;
        private string _fontFamily;
        private float _fontSize;
        private int _dpi;
        private bool _zooming;
        private bool _panning;
        private Point _mouseDownLocation;
        private PlotViewState _mouseDownState;
        private long _lastWheelZoomTime;
        private PlotCurve _toolTipCurve;
        private int _toolTipPointId;


        // Properties                                                                                                               
        public bool ShowPointValues
        {
            get { return tsmiShowPointValues.Checked; }
            set { tsmiShowPointValues.Checked = value; }
        }
        public bool ShowSaveImageItem
        {
            get { return tsmiSaveImageAs.Available; }
            set { tsmiSaveImageAs.Available = value; }
        }
        public bool ShowGrid { get { return Plot.Grid.IsVisible; } set { Plot.Grid.IsVisible = value; } }
        [System.ComponentModel.Browsable(false)]
        public PlotAxis XAxis { get { return _xAxis; } }
        [System.ComponentModel.Browsable(false)]
        public PlotAxis YAxis { get { return _yAxis; } }
        [System.ComponentModel.Browsable(false)]
        public PlotAxis Y2Axis { get { return _y2Axis; } }
        [System.ComponentModel.Browsable(false)]
        public PlotLegend PlotLegend { get { return _plotLegend; } }
        [System.ComponentModel.Browsable(false)]
        public IReadOnlyList<PlotCurve> Curves { get { return _curves; } }
        [System.ComponentModel.Browsable(false)]
        public ContextMenuStrip PlotMenu { get { return cmsPlot; } }
        internal float FigureWidth { get { return ClientSize.Width; } }
        private PlotAxis[] AllAxes { get { return new PlotAxis[] { _xAxis, _yAxis, _y2Axis }; } }
        private float DpiScale { get { return _dpi / 96F; } }


        // Events                                                                                                                   
        // Gives the text of the tool tip of a point; without it the tool tip shows the values of the point
        public event Func<PlotCurve, int, string> PointValueNeeded;
        // Occurs before the context menu opens
        public event Action<Point> PlotMenuOpening;
        // Restores the default scale; without it the limits of all axes become automatic
        public event Action DefaultScaleRequested;


        // Constructors                                                                                                             
        internal void ApplyPalette()
        {
            ScottPlot.Color ink = ScottPlot.Color.FromColor(DarkTheme.Ink);
            Plot.FigureBackground.Color = DarkTheme.Enabled ? ScottPlot.Color.FromColor(DarkTheme.Surface) : Colors.White;
            Plot.DataBackground.Color = DarkTheme.Enabled ? ScottPlot.Color.FromColor(DarkTheme.Input) : Colors.White;
            Plot.Axes.Color(ink);
            _plotLegend.LabelStyle.ForeColor = ink;
            _zeroLine.Color = _zeroLineY2.Color = ink;
            System.Drawing.Color gridColor = DarkTheme.Enabled ? DarkTheme.GridLine : System.Drawing.Color.Gainsboro;
            Plot.Grid.MajorLineColor = ScottPlot.Color.FromColor(gridColor);
        }
        public PlotView()
        {
            InitializeComponent();
            //
            _curves = new List<PlotCurve>();
            _viewStates = new Stack<PlotViewState>();
            _xAxis = new PlotAxis(Plot.Axes.Bottom);
            _yAxis = new PlotAxis(Plot.Axes.Left);
            _y2Axis = new PlotAxis(Plot.Axes.Right);
            _y2Axis.Visible = false;
            _plotLegend = new PlotLegend(this);
            ScottPlot.Color ink = ScottPlot.Color.FromColor(DarkTheme.Ink);
            _zeroLine = Plot.Add.HorizontalLine(0, 1, ink);
            _zeroLineY2 = Plot.Add.HorizontalLine(0, 1, ink);
            _zeroLineY2.Axes.YAxis = Plot.Axes.Right;
            _fontFamily = "Arial";
            _fontSize = 12;
            _dpi = DeviceDpi;
            //
            Plot.Add.Plottable(_plotLegend);
            Plot.Axes.AddPanel(_plotLegend);
            Plot.HideLegend();
            ApplyPalette();
            if (Plot.ZoomRectangle is ZoomRectangle zoomRectangle)
            {
                zoomRectangle.FillStyle.Color = Colors.Gray.WithAlpha(0.15);
                zoomRectangle.LineStyle = new LineStyle(1, Colors.Gray);
            }
            // The plot view handles the mouse and the keyboard by itself
            UserInputProcessor.Disable();
            Menu = null;
            MouseDown += PlotView_MouseDown;
            MouseMove += PlotView_MouseMove;
            MouseUp += PlotView_MouseUp;
            MouseWheel += PlotView_MouseWheel;
            MouseLeave += PlotView_MouseLeave;
            DoubleClick += PlotView_DoubleClick;
            //
            UpdateFonts();
        }


        // Event handlers                                                                                                           
        private void PlotView_MouseDown(object sender, MouseEventArgs e)
        {
            HidePointValue();
            if (_zooming || _panning)
            {
                CancelDrag();
                return;
            }
            if (!IsInsideAxes(e.Location)) return;
            //
            _panning = e.Button == MouseButtons.Middle ||
                       e.Button == MouseButtons.Left && ModifierKeys.HasFlag(Keys.Control);
            _zooming = !_panning && e.Button == MouseButtons.Left;
            if (!_zooming && !_panning) return;
            //
            _mouseDownLocation = e.Location;
            _mouseDownState = new PlotViewState(AllAxes, _panning);
        }
        private void PlotView_MouseMove(object sender, MouseEventArgs e)
        {
            // The release of the button was not seen
            if ((_panning || _zooming) && e.Button == MouseButtons.None) CancelDrag();
            //
            if (_panning)
            {
                PanTo(e.Location);
                Refresh();
            }
            else if (_zooming)
            {
                PixelRect dataRect = Plot.LastRender.DataRect;
                Plot.ZoomRectangle.IsVisible = true;
                Plot.ZoomRectangle.MouseDown = new Pixel(_mouseDownLocation.X, _mouseDownLocation.Y);
                Plot.ZoomRectangle.MouseUp = new Pixel(Math.Clamp(e.X, dataRect.Left, dataRect.Right),
                                                       Math.Clamp(e.Y, dataRect.Top, dataRect.Bottom));
                Refresh();
            }
            else if (e.Button == MouseButtons.None) UpdatePointValue(e.Location);
            //
            if (_panning) Cursor = Cursors.SizeAll;
            else Cursor = _zooming || IsInsideAxes(e.Location) ? Cursors.Cross : Cursors.Default;
        }
        private void PlotView_MouseUp(object sender, MouseEventArgs e)
        {
            if (_panning)
            {
                _panning = false;
                if (e.Location != _mouseDownLocation) _viewStates.Push(_mouseDownState);
            }
            else if (_zooming)
            {
                _zooming = false;
                Plot.ZoomRectangle.IsVisible = false;
                ZoomToRectangle(_mouseDownLocation, e.Location);
                Refresh();
            }
            else if (e.Button == MouseButtons.Right)
            {
                HidePointValue();
                PlotMenuOpening?.Invoke(e.Location);
                tsmiUnZoom.Enabled = _viewStates.Count > 0;
                tsmiUnZoom.Text = _viewStates.Count > 0 && _viewStates.Peek().IsPan ? "Un-Pan" : "Un-Zoom";
                tsmiUndoAllZoomPan.Enabled = _viewStates.Count > 0;
                cmsPlot.Show(this, e.Location);
            }
        }
        private void PlotView_MouseWheel(object sender, MouseEventArgs e)
        {
            // An unhandled wheel message is passed on to the parent, which is this control once more
            if (e is HandledMouseEventArgs handledArgs) handledArgs.Handled = true;
            if (e.Delta == 0 || _zooming || _panning || !IsInsideAxes(e.Location)) return;
            //
            HidePointValue();
            PlotViewState state = new PlotViewState(AllAxes, false);
            double range = 1 - Math.Sign(e.Delta) * _wheelZoomStep;
            if (!SetFractions(0.5 - range / 2, 0.5 + range / 2, 0.5 - range / 2, 0.5 + range / 2)) return;
            // The steps of one turn of the wheel are undone together
            long time = Environment.TickCount64;
            if (_viewStates.Count == 0 || time - _lastWheelZoomTime > _wheelZoomJoinTime) _viewStates.Push(state);
            _lastWheelZoomTime = time;
            Refresh();
        }
        private void PlotView_MouseLeave(object sender, EventArgs e)
        {
            HidePointValue();
        }
        // The second press of a double click starts no zoom, and a dialog can take over the release of the button
        private void PlotView_DoubleClick(object sender, EventArgs e)
        {
            if (_zooming || _panning) CancelDrag();
        }
        private void Child_MouseEnter(object sender, EventArgs e)
        {
            OnMouseEnter(e);
        }
        private void Child_MouseLeave(object sender, EventArgs e)
        {
            OnMouseLeave(e);
        }
        private void tsmiCopy_Click(object sender, EventArgs e)
        {
            try
            {
                using (Bitmap image = GetImage()) Clipboard.SetImage(image);
            }
            catch (Exception ex)
            {
                CaeGlobals.ExceptionTools.Show(this, ex);
            }
        }
        private void tsmiSaveImageAs_Click(object sender, EventArgs e)
        {
            try
            {
                SaveImageAs();
            }
            catch (Exception ex)
            {
                CaeGlobals.ExceptionTools.Show(this, ex);
            }
        }
        private void tsmiUnZoom_Click(object sender, EventArgs e)
        {
            if (_viewStates.Count > 0) _viewStates.Pop().Restore();
            _lastWheelZoomTime = 0;
            Refresh();
        }
        private void tsmiUndoAllZoomPan_Click(object sender, EventArgs e)
        {
            while (_viewStates.Count > 0) _viewStates.Pop().Restore();
            Refresh();
        }
        private void tsmiSetScaleToDefault_Click(object sender, EventArgs e)
        {
            RestoreDefaultScale();
        }


        // Methods                                                                                                                  
        // The control the plot is drawn on, which covers the plot view, is made again with the handle of the plot view
        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            //
            e.Control.MouseEnter += Child_MouseEnter;
            e.Control.MouseLeave += Child_MouseLeave;
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // The constructor of the base class already creates the handle
            if (_plotLegend != null) UpdateDpi(DeviceDpi);
        }
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            //
            UpdateDpi(DeviceDpi);
        }
        // The handle is created before the control has a parent, so the DPI is the one of the form it is placed on
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            //
            UpdateDpiToForm();
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            //
            if (Visible) UpdateDpiToForm();
        }
        private void UpdateDpiToForm()
        {
            Form form = FindForm();
            if (_plotLegend == null || form == null || !form.IsHandleCreated || form.DeviceDpi == _dpi) return;
            //
            UpdateDpi(form.DeviceDpi);
        }
        // Also called for a plot view outside of the control tree, which does not learn of a change
        public void UpdateDpi(int dpi)
        {
            _dpi = dpi;
            UpdateFonts();
            UpdateCurveStyles();
            Refresh();
        }
        public void AddCurve(PlotCurve curve)
        {
            curve.CreateScatter(Plot, curve.IsY2Axis ? _y2Axis : _yAxis);
            curve.ApplyStyle(DpiScale);
            _curves.Add(curve);
            // The first curve lies on top of the others
            Plot.MoveToBottom(curve.Scatter);
            Plot.MoveToBottom(_zeroLine);
            Plot.MoveToBottom(_zeroLineY2);
        }
        public void RemoveCurve(PlotCurve curve)
        {
            if (_curves.Remove(curve)) Plot.Remove(curve.Scatter);
        }
        public void ClearCurves()
        {
            foreach (PlotCurve curve in _curves) Plot.Remove(curve.Scatter);
            _curves.Clear();
        }
        public void UpdateCurveStyles()
        {
            foreach (PlotCurve curve in _curves) curve.ApplyStyle(DpiScale);
        }
        public void SetFont(string fontFamily, float fontSize)
        {
            _fontFamily = fontFamily;
            _fontSize = fontSize;
            UpdateFonts();
        }
        // The font size is in the pixels of the 100 % scale
        private void UpdateFonts()
        {
            float scale = DpiScale;
            _plotLegend.DpiScale = scale;
            UpdateFont(_plotLegend.LabelStyle);
            foreach (PlotAxis plotAxis in AllAxes)
            {
                IAxis axis = plotAxis.Axis;
                UpdateFont(axis.Label);
                axis.Label.Bold = true;
                UpdateFont(axis.TickLabelStyle);
                axis.MajorTickStyle.Length = 5 * scale;
                axis.MinorTickStyle.Length = 3 * scale;
                // The first value counts for the vertical and the second one for the horizontal axes
                if (axis is AxisBase axisBase)
                {
                    axisBase.PaddingOutsideAxisLabels = new PixelPadding(4 * scale, 3 * scale);
                    axisBase.PaddingBetweenTickAndAxisLabels = new PixelPadding(8 * scale, 4 * scale);
                }
            }
            UpdateFont(Plot.Axes.Title.Label);
            Plot.Axes.Title.Label.Bold = true;
            // Room for the halves of the last labels
            Plot.Axes.Right.MinimumSize = 20 * scale;
            Plot.Axes.Top.MinimumSize = 8 * scale;
            Plot.Axes.Top.MaximumSize = 8 * scale;
        }
        private void UpdateFont(LabelStyle labelStyle)
        {
            labelStyle.FontName = _fontFamily;
            labelStyle.FontSize = _fontSize * DpiScale;
        }
        public void SetMessage(string message)
        {
            Plot.Title(message ?? "");
            Plot.Axes.Title.IsVisible = !string.IsNullOrEmpty(message);
            Plot.Axes.Title.Label.ForeColor = Colors.Red;
            UpdateFonts();
        }
        // Computes the automatic limits from the points of the visible curves
        public void UpdateAutoLimits()
        {
            double[] min = new double[] { double.MaxValue, double.MaxValue, double.MaxValue };
            double[] max = new double[] { double.MinValue, double.MinValue, double.MinValue };
            foreach (PlotCurve curve in _curves)
            {
                if (!curve.Visible) continue;
                //
                int id = curve.IsY2Axis ? 2 : 1;
                PlotAxis yAxis = curve.IsY2Axis ? _y2Axis : _yAxis;
                for (int i = 0; i < curve.Count; i++)
                {
                    double x = curve.XValues[i];
                    double y = curve.YValues[i];
                    if (!curve.IsPointValid(i, yAxis)) continue;
                    //
                    min[0] = Math.Min(min[0], x);
                    max[0] = Math.Max(max[0], x);
                    min[id] = Math.Min(min[id], y);
                    max[id] = Math.Max(max[id], y);
                }
            }
            _xAxis.UpdateAutoLimits(min[0], max[0]);
            _yAxis.UpdateAutoLimits(min[1], max[1]);
            _y2Axis.UpdateAutoLimits(min[2], max[2]);
        }
        public void ClearViewHistory()
        {
            _viewStates.Clear();
        }
        public void RestoreDefaultScale()
        {
            ClearViewHistory();
            foreach (PlotAxis axis in AllAxes) axis.ResetToAuto();
            if (DefaultScaleRequested != null) DefaultScaleRequested();
            else UpdateAutoLimits();
            Refresh();
        }
        public override void Refresh()
        {
            if (_xAxis != null) UpdateZeroLines();
            base.Refresh();
        }
        private void UpdateZeroLines()
        {
            _zeroLine.IsVisible = IsZeroInside(_yAxis);
            _zeroLineY2.IsVisible = _y2Axis.Visible && _y2Axis.AlignedTo == null && IsZeroInside(_y2Axis);
        }
        private static bool IsZeroInside(PlotAxis axis)
        {
            return !axis.IsLogarithmic && axis.Min < 0 && axis.Max > 0;
        }
        public bool IsInsideAxes(Point location)
        {
            return Plot.LastRender.DataRect.Contains(location.X, location.Y);
        }
        private void CancelDrag()
        {
            _zooming = false;
            _panning = false;
            Plot.ZoomRectangle.IsVisible = false;
            _mouseDownState.Restore();
            Refresh();
        }
        private void PanTo(Point location)
        {
            PixelRect dataRect = Plot.LastRender.DataRect;
            _mouseDownState.Restore();
            double x = (_mouseDownLocation.X - location.X) / dataRect.Width;
            double y = (location.Y - _mouseDownLocation.Y) / dataRect.Height;
            SetFractions(x, 1 + x, y, 1 + y);
        }
        private void ZoomToRectangle(Point point1, Point point2)
        {
            PixelRect dataRect = Plot.LastRender.DataRect;
            float left = Math.Clamp(Math.Min(point1.X, point2.X), dataRect.Left, dataRect.Right);
            float right = Math.Clamp(Math.Max(point1.X, point2.X), dataRect.Left, dataRect.Right);
            float top = Math.Clamp(Math.Min(point1.Y, point2.Y), dataRect.Top, dataRect.Bottom);
            float bottom = Math.Clamp(Math.Max(point1.Y, point2.Y), dataRect.Top, dataRect.Bottom);
            if (right - left < _minZoomRectangleSize || bottom - top < _minZoomRectangleSize) return;
            //
            if (SetFractions((left - dataRect.Left) / dataRect.Width, (right - dataRect.Left) / dataRect.Width,
                             (dataRect.Bottom - bottom) / dataRect.Height, (dataRect.Bottom - top) / dataRect.Height))
                _viewStates.Push(_mouseDownState);
        }
        // Sets the limits of all axes to fractions of their ranges, or none when an axis cannot show its new range
        private bool SetFractions(double left, double right, double bottom, double top)
        {
            PlotAxis[] axes = AllAxes;
            double[] min = new double[axes.Length];
            double[] max = new double[axes.Length];
            for (int i = 0; i < axes.Length; i++)
            {
                if (!axes[i].GetLimitsAtFractions(i == 0 ? left : bottom, i == 0 ? right : top, out min[i], out max[i]))
                    return false;
            }
            for (int i = 0; i < axes.Length; i++) axes[i].SetManualLimits(min[i], max[i]);
            return true;
        }
        public PointF GetPointLocation(PlotCurve curve, int index)
        {
            PixelRect dataRect = Plot.LastRender.DataRect;
            PlotAxis yAxis = curve.IsY2Axis ? _y2Axis : _yAxis;
            if (!curve.IsPointValid(index, yAxis)) return new PointF(float.NaN, float.NaN);
            //
            return new PointF(_xAxis.Axis.GetPixel(curve.XValues[index], dataRect),
                              yAxis.Axis.GetPixel(yAxis.ToScale(curve.YValues[index]), dataRect));
        }
        private bool GetNearestPoint(Point location, out PlotCurve nearestCurve, out int pointId)
        {
            nearestCurve = null;
            pointId = -1;
            if (!IsInsideAxes(location)) return false;
            //
            float tolerance = _pointTolerance * DpiScale;
            double minDistance = tolerance * tolerance;
            foreach (PlotCurve curve in _curves)
            {
                if (!curve.Visible) continue;
                //
                for (int i = 0; i < curve.Count; i++)
                {
                    PointF point = GetPointLocation(curve, i);
                    double dx = point.X - location.X;
                    double dy = point.Y - location.Y;
                    double distance = dx * dx + dy * dy;
                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        nearestCurve = curve;
                        pointId = i;
                    }
                }
            }
            return nearestCurve != null;
        }
        private void UpdatePointValue(Point location)
        {
            PlotCurve curve;
            int pointId;
            if (!ShowPointValues || !GetNearestPoint(location, out curve, out pointId))
            {
                HidePointValue();
                return;
            }
            if (curve == _toolTipCurve && pointId == _toolTipPointId) return;
            //
            _toolTipCurve = curve;
            _toolTipPointId = pointId;
            string text = GetPointValue(curve, pointId);
            int offset = (int)(16 * DpiScale);
            if (string.IsNullOrEmpty(text)) ttPointValue.Hide(this);
            else ttPointValue.Show(text, this, location.X + offset, location.Y + offset);
        }
        public string GetPointValue(PlotCurve curve, int index)
        {
            if (PointValueNeeded != null) return PointValueNeeded(curve, index);
            //
            return string.Format(CultureInfo.CurrentCulture, "( {0:G}, {1:G} )", curve.XValues[index], curve.YValues[index]);
        }
        private void HidePointValue()
        {
            if (_toolTipCurve == null) return;
            //
            _toolTipCurve = null;
            ttPointValue.Hide(this);
        }
        public Bitmap GetImage()
        {
            UpdateZeroLines();
            using (ScottPlot.Image image = Plot.GetImage(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height)))
            using (MemoryStream stream = new MemoryStream(image.GetImageBytes(ScottPlot.ImageFormat.Png)))
            using (Bitmap bitmap = new Bitmap(stream))
            {
                return new Bitmap(bitmap);
            }
        }
        public void SaveImageAs()
        {
            sfdImage.FileName = "";
            if (sfdImage.ShowDialog(this) == DialogResult.OK) SaveImage(sfdImage.FileName);
        }
        public void SaveImage(string fileName)
        {
            string extension = Path.GetExtension(fileName).ToLowerInvariant();
            if (extension == ".svg")
            {
                UpdateZeroLines();
                Plot.SaveSvg(fileName, ClientSize.Width, ClientSize.Height);
                return;
            }
            //
            System.Drawing.Imaging.ImageFormat format;
            switch (extension)
            {
                case ".jpg":
                case ".jpeg": format = System.Drawing.Imaging.ImageFormat.Jpeg; break;
                case ".gif": format = System.Drawing.Imaging.ImageFormat.Gif; break;
                case ".tif":
                case ".tiff": format = System.Drawing.Imaging.ImageFormat.Tiff; break;
                case ".bmp": format = System.Drawing.Imaging.ImageFormat.Bmp; break;
                default: format = System.Drawing.Imaging.ImageFormat.Png; break;
            }
            using (Bitmap image = GetImage()) image.Save(fileName, format);
        }
    }
}
