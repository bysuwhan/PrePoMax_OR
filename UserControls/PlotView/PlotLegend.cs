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
using ScottPlot;

namespace UserControls
{
    // The legend of a plot view, a panel beside the axes or a plottable drawn over the curves inside of them. Above and
    // below the plot the curves are arranged in as many columns as fit
    public class PlotLegend : IPanel, IPlottable
    {
        // Variables                                                                                                                
        private readonly PlotView _plotView;
        private readonly LabelStyle _labelStyle;
        private readonly List<PlotCurve> _curves;
        private readonly List<PixelRect> _itemRects;
        private float[] _columnWidths;
        private float _rowHeight;
        private PixelSize _size;


        // Properties                                                                                                               
        public XYPlotLegendPositionEnum Position { get; set; }
        public bool Visible { get; set; }
        public bool ShowBorder { get; set; }
        public bool IsInside
        {
            get
            {
                return Position == XYPlotLegendPositionEnum.InsideTopLeft ||
                       Position == XYPlotLegendPositionEnum.InsideTopRight ||
                       Position == XYPlotLegendPositionEnum.InsideBotLeft ||
                       Position == XYPlotLegendPositionEnum.InsideBotRight;
            }
        }
        public Edge Edge
        {
            get
            {
                switch (Position)
                {
                    case XYPlotLegendPositionEnum.BottomCenter:
                    case XYPlotLegendPositionEnum.Bottom:
                    case XYPlotLegendPositionEnum.BottomFlushLeft: return Edge.Bottom;
                    case XYPlotLegendPositionEnum.Left: return Edge.Left;
                    case XYPlotLegendPositionEnum.Right: return Edge.Right;
                    default: return Edge.Top;
                }
            }
        }
        public LabelStyle LabelStyle { get { return _labelStyle; } }
        public float DpiScale { get; set; }
        public bool IsVisible { get; set; }
        public float MinimumSize { get; set; }
        public float MaximumSize { get; set; }
        public bool ShowDebugInformation { get; set; }
        public IAxes Axes { get; set; }
        public IEnumerable<LegendItem> LegendItems { get { return LegendItem.None; } }
        private float Margin { get { return 6 * DpiScale; } }
        private float Padding { get { return 4 * DpiScale; } }
        private float ItemSpacing { get { return 12 * DpiScale; } }
        private float SymbolWidth { get { return 2.6F * _labelStyle.FontSize; } }
        private float SymbolSpacing { get { return 0.7F * _labelStyle.FontSize; } }


        // Constructors                                                                                                             
        public PlotLegend(PlotView plotView)
        {
            _plotView = plotView;
            _labelStyle = new LabelStyle();
            if (DarkTheme.Enabled) _labelStyle.ForeColor = ScottPlot.Color.FromColor(DarkTheme.Text);
            _curves = new List<PlotCurve>();
            _itemRects = new List<PixelRect>();
            //
            Position = XYPlotLegendPositionEnum.TopCenter;
            Visible = true;
            DpiScale = 1;
            IsVisible = true;
            MaximumSize = float.MaxValue;
            Axes = new Axes();
        }


        // Methods                                                                                                                  
        public AxisLimits GetAxisLimits()
        {
            return AxisLimits.NoLimits;
        }
        public PlotCurve GetCurveAtPoint(float x, float y)
        {
            for (int i = 0; i < _itemRects.Count; i++)
                if (_itemRects[i].Contains(x, y)) return _curves[i];
            return null;
        }
        // The panel is measured before the layout of each drawing
        public float Measure(Paint paint)
        {
            _itemRects.Clear();
            Arrange(paint);
            if (_curves.Count == 0 || IsInside) return 0;
            else if (Edge == Edge.Left || Edge == Edge.Right) return _size.Width + 2 * Margin;
            else return _size.Height + 2 * Margin;
        }
        private void Arrange(Paint paint)
        {
            _curves.Clear();
            if (Visible)
            {
                foreach (PlotCurve curve in _plotView.Curves)
                    if (curve.ShowInLegend && !string.IsNullOrEmpty(curve.Name)) _curves.Add(curve);
            }
            if (_curves.Count == 0) return;
            //
            _rowHeight = 0;
            float[] widths = new float[_curves.Count];
            for (int i = 0; i < _curves.Count; i++)
            {
                _labelStyle.Bold = _curves[i].BoldName;
                MeasuredText text = _labelStyle.Measure(_curves[i].Name, paint);
                widths[i] = SymbolWidth + SymbolSpacing + text.Width;
                _rowHeight = Math.Max(_rowHeight, text.Height);
            }
            _rowHeight = (float)Math.Ceiling(1.1F * _rowHeight);
            //
            bool singleColumn = IsInside || Edge == Edge.Left || Edge == Edge.Right;
            float availableWidth = _plotView.FigureWidth - 2 * Margin - 2 * Padding;
            float width = 0;
            for (int columnCount = singleColumn ? 1 : _curves.Count; columnCount >= 1; columnCount--)
            {
                _columnWidths = new float[columnCount];
                for (int i = 0; i < widths.Length; i++)
                    _columnWidths[i % columnCount] = Math.Max(_columnWidths[i % columnCount], widths[i]);
                //
                width = (columnCount - 1) * ItemSpacing;
                foreach (float columnWidth in _columnWidths) width += columnWidth;
                if (width <= availableWidth) break;
            }
            int rowCount = (_curves.Count + _columnWidths.Length - 1) / _columnWidths.Length;
            _size = new PixelSize(width + 2 * Padding, rowCount * _rowHeight + 2 * Padding);
        }
        public PixelRect GetPanelRect(PixelRect dataRect, float size, float offset, Paint paint)
        {
            switch (Edge)
            {
                case Edge.Left:
                    return new PixelRect(dataRect.Left - offset - size, dataRect.Left - offset, dataRect.Bottom,
                                         dataRect.Top);
                case Edge.Right:
                    return new PixelRect(dataRect.Right + offset, dataRect.Right + offset + size, dataRect.Bottom,
                                         dataRect.Top);
                case Edge.Bottom:
                    return new PixelRect(dataRect.Left, dataRect.Right, dataRect.Bottom + offset + size,
                                         dataRect.Bottom + offset);
                default:
                    return new PixelRect(dataRect.Left, dataRect.Right, dataRect.Top - offset,
                                         dataRect.Top - offset - size);
            }
        }
        // The panel beside the axes
        public void Render(RenderPack rp, float size, float offset)
        {
            if (_curves.Count == 0 || IsInside) return;
            //
            float x;
            float y;
            PixelRect rect = GetPanelRect(rp.DataRect, size, offset, rp.Paint);
            if (Edge == Edge.Left || Edge == Edge.Right)
            {
                x = rect.Left + Margin;
                y = rect.Top;
            }
            else
            {
                y = rect.Top + Margin;
                if (Position == XYPlotLegendPositionEnum.TopFlushLeft ||
                    Position == XYPlotLegendPositionEnum.BottomFlushLeft) x = rp.FigureRect.Left + Margin;
                else if (Position == XYPlotLegendPositionEnum.Top || Position == XYPlotLegendPositionEnum.Bottom)
                    x = Math.Max(rp.FigureRect.Left + Margin, rp.DataRect.Right - _size.Width);
                else
                {
                    x = rp.DataRect.HorizontalCenter - _size.Width / 2;
                    x = Math.Min(x, rp.FigureRect.Right - Margin - _size.Width);
                    x = Math.Max(x, rp.FigureRect.Left + Margin);
                }
            }
            Draw(rp, x, y);
        }
        // The plottable inside the axes
        public void Render(RenderPack rp)
        {
            if (_curves.Count == 0 || !IsInside) return;
            //
            bool left = Position == XYPlotLegendPositionEnum.InsideTopLeft ||
                        Position == XYPlotLegendPositionEnum.InsideBotLeft;
            bool top = Position == XYPlotLegendPositionEnum.InsideTopLeft ||
                       Position == XYPlotLegendPositionEnum.InsideTopRight;
            Draw(rp, left ? rp.DataRect.Left + Margin : rp.DataRect.Right - Margin - _size.Width,
                 top ? rp.DataRect.Top + Margin : rp.DataRect.Bottom - Margin - _size.Height);
        }
        private void Draw(RenderPack rp, float x, float y)
        {
            x = (float)Math.Round(x);
            y = (float)Math.Round(y);
            PixelRect rect = new PixelRect(new Pixel(x, y), _size);
            ScottPlot.Color fill = DarkTheme.Enabled ? ScottPlot.Color.FromColor(DarkTheme.Surface) : Colors.White;
            Drawing.FillRectangle(rp.Canvas, rect, rp.Paint, new FillStyle() { Color = fill });
            if (ShowBorder) Drawing.DrawRectangle(rp.Canvas, rect, rp.Paint, new LineStyle(1, _labelStyle.ForeColor));
            //
            _itemRects.Clear();
            float left = x + Padding;
            float top = y + Padding;
            for (int i = 0; i < _curves.Count; i++)
            {
                int column = i % _columnWidths.Length;
                if (column == 0 && i > 0)
                {
                    left = x + Padding;
                    top += _rowHeight;
                }
                DrawItem(rp, _curves[i], left, top + _rowHeight / 2);
                _itemRects.Add(new PixelRect(new Pixel(left, top), _columnWidths[column], _rowHeight));
                left += _columnWidths[column] + ItemSpacing;
            }
        }
        private void DrawItem(RenderPack rp, PlotCurve curve, float x, float y)
        {
            y = (float)Math.Floor(y) + 0.5F;
            LineStyle lineStyle = curve.GetLineStyle(DpiScale);
            Drawing.DrawLine(rp.Canvas, rp.Paint, new Pixel(x, y), new Pixel(x + SymbolWidth, y), lineStyle);
            MarkerStyle markerStyle = curve.GetMarkerStyle(DpiScale);
            if (markerStyle.IsVisible)
                Drawing.DrawMarker(rp.Canvas, rp.Paint, new Pixel(x + SymbolWidth / 2, y), markerStyle);
            //
            _labelStyle.Bold = curve.BoldName;
            _labelStyle.Alignment = Alignment.MiddleLeft;
            _labelStyle.Render(rp.Canvas, new Pixel(x + SymbolWidth + SymbolSpacing, y), rp.Paint, curve.Name);
        }
    }
}
