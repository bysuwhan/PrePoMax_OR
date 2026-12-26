// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using ScottPlot;
using ScottPlot.Plottables;
using SkiaSharp;
using Color = System.Drawing.Color;

namespace UserControls
{
    // A curve of a plot view. A point with a value that is not finite is a gap, as is a value that a logarithmic axis
    // cannot show
    public class PlotCurve
    {
        // Variables                                                                                                                
        private readonly string _id;
        private double[] _xValues;
        private double[] _yValues;


        // Properties                                                                                                               
        public string Id { get { return _id; } }
        public string Name { get; set; }
        public double[] XValues { get { return _xValues; } }
        public double[] YValues { get { return _yValues; } }
        public int Count { get { return _xValues.Length; } }
        public Color Color { get; set; }
        public float LineWidth { get; set; }
        public DashStyle DashStyle { get; set; }
        public float SymbolSize { get; set; }
        public bool SymbolFilled { get; set; }
        public bool ScaledToDpi { get; set; }
        public bool Visible { get; set; }
        public bool ShowInLegend { get; set; }
        public bool BoldName { get; set; }
        public bool IsY2Axis { get; set; }
        internal Scatter Scatter { get; private set; }


        // Constructors                                                                                                             
        public PlotCurve(string name, double[] xValues, double[] yValues, Color color)
        {
            int count = Math.Min(xValues.Length, yValues.Length);
            _id = name;
            _xValues = new double[count];
            _yValues = new double[count];
            Array.Copy(xValues, _xValues, count);
            Array.Copy(yValues, _yValues, count);
            //
            Name = name;
            Color = color;
            LineWidth = 1;
            DashStyle = DashStyle.Solid;
            SymbolSize = 0;
            SymbolFilled = true;
            ScaledToDpi = true;
            Visible = true;
            ShowInLegend = true;
            BoldName = false;
            IsY2Axis = false;
        }


        // Methods                                                                                                                  
        public bool IsPointValid(int index, PlotAxis yAxis)
        {
            return double.IsFinite(_xValues[index]) && double.IsFinite(_yValues[index]) &&
                   (!yAxis.IsLogarithmic || _yValues[index] > 0);
        }
        internal void CreateScatter(Plot plot, PlotAxis yAxis)
        {
            Coordinates[] points = new Coordinates[Count];
            for (int i = 0; i < points.Length; i++)
            {
                if (IsPointValid(i, yAxis)) points[i] = new Coordinates(_xValues[i], yAxis.ToScale(_yValues[i]));
                else points[i] = Coordinates.NaN;
            }
            Scatter = plot.Add.Scatter(points);
            Scatter.Axes.YAxis = (IYAxis)yAxis.Axis;
        }
        internal void ApplyStyle(float dpiScale)
        {
            Scatter.IsVisible = Visible;
            Scatter.LineStyle = GetLineStyle(dpiScale);
            Scatter.MarkerStyle = GetMarkerStyle(dpiScale);
        }
        internal LineStyle GetLineStyle(float dpiScale)
        {
            float width = LineWidth * (ScaledToDpi ? dpiScale : 1);
            LineStyle lineStyle = new LineStyle(width, ScottPlot.Color.FromColor(Color), GetLinePattern(width));
            lineStyle.AntiAlias = true;
            lineStyle.StrokeCap = SKStrokeCap.Butt;
            lineStyle.StrokeJoin = SKStrokeJoin.Round;
            return lineStyle;
        }
        internal MarkerStyle GetMarkerStyle(float dpiScale)
        {
            if (SymbolSize <= 0) return MarkerStyle.None;
            //
            float scale = ScaledToDpi ? dpiScale : 1;
            MarkerShape shape = SymbolFilled ? MarkerShape.FilledCircle : MarkerShape.OpenCircle;
            MarkerStyle markerStyle = new MarkerStyle(shape, SymbolSize * scale, ScottPlot.Color.FromColor(Color));
            if (!SymbolFilled) markerStyle.LineWidth = scale;
            return markerStyle;
        }
        // The lengths of the dashes grow with the width of the line
        private LinePattern GetLinePattern(float width)
        {
            float[] intervals;
            float unit = Math.Max(1, width);
            switch (DashStyle)
            {
                case DashStyle.Dash: intervals = new float[] { 3, 1 }; break;
                case DashStyle.Dot: intervals = new float[] { 1, 1 }; break;
                case DashStyle.DashDot: intervals = new float[] { 3, 1, 1, 1 }; break;
                case DashStyle.DashDotDot: intervals = new float[] { 3, 1, 1, 1, 1, 1 }; break;
                default: return LinePattern.Solid;
            }
            for (int i = 0; i < intervals.Length; i++) intervals[i] *= unit;
            return new LinePattern(intervals, 0, DashStyle.ToString());
        }
    }
}
