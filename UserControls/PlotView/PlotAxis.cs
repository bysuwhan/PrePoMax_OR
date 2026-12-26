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
using System.Globalization;
using System.Text;
using ScottPlot;

namespace UserControls
{
    // An axis of a plot view. The automatic limits lie on the major ticks. The minimum and the maximum are automatic each
    // for itself, and an automatic minimum can be held at a fixed value. The scale of a logarithmic axis is the decimal
    // logarithm of its values, since the axes of the plot are linear
    public class PlotAxis : ITickGenerator
    {
        // Variables                                                                                                                
        private const int _targetMajorStepCount = 7;
        private const int _targetMinorStepCount = 5;
        private const double _grace = 0.1;
        private const double _zeroLever = 0.25;
        private const double _maxLogarithm = 200;
        private const double _maxValue = 1E100;
        private const string _superscripts = "⁰¹²³⁴⁵⁶⁷⁸⁹";
        private readonly IAxis _axis;
        private double _min;
        private double _max;
        private double _autoStep;
        private Tick[] _ticks;


        // Properties                                                                                                               
        public string Title { get; set; }
        public bool Visible { get; set; }
        public bool IsLogarithmic { get; set; }
        public double Min { get { return _min; } }
        public double Max { get { return _max; } }
        public bool MinAuto { get; set; }
        public bool MaxAuto { get; set; }
        public bool IsAuto { get { return MinAuto && MaxAuto; } }
        public double? FixedMin { get; set; }
        // The step of the major ticks in decades
        public double LogarithmicStep { get; set; }
        // The major ticks lie on the grid lines of this axis
        public PlotAxis AlignedTo { get; set; }
        public bool ShowMinorTicks { get; set; }
        public Tick[] Ticks { get { return _ticks; } }
        public int MaxTickCount { get; set; }
        // The step of the automatic limits, kept while the limits stay the same
        internal double AutoStep { get { return _autoStep; } set { _autoStep = value; } }
        internal IAxis Axis { get { return _axis; } }
        private double ScaleMin { get { return ToScale(_min); } }
        private double ScaleMax { get { return ToScale(_max); } }


        // Constructors                                                                                                             
        public PlotAxis(IAxis axis)
        {
            _axis = axis;
            _axis.TickGenerator = this;
            _ticks = new Tick[0];
            //
            Title = "";
            Visible = true;
            LogarithmicStep = 1;
            ShowMinorTicks = true;
            MaxTickCount = 1000;
            MinAuto = true;
            MaxAuto = true;
            SetLimits(0, 1);
        }


        // Methods                                                                                                                  
        public double ToScale(double value)
        {
            return IsLogarithmic ? Math.Log10(value) : value;
        }
        public double FromScale(double value)
        {
            return IsLogarithmic ? Math.Pow(10, value) : value;
        }
        // Sets the limits without a change of the automatic scaling
        public void SetLimits(double min, double max)
        {
            _min = min;
            _max = max;
            _autoStep = 0;
            _axis.Min = ScaleMin;
            _axis.Max = ScaleMax;
        }
        public void SetManualLimits(double min, double max)
        {
            MinAuto = false;
            MaxAuto = false;
            if (AreLimitsValid(min, max)) SetLimits(min, max);
        }
        public void ResetToAuto()
        {
            MinAuto = true;
            MaxAuto = true;
        }
        private bool AreLimitsValid(double min, double max)
        {
            if (!double.IsFinite(min) || !double.IsFinite(max) || max <= min) return false;
            if (!IsLogarithmic)
            {
                double size = Math.Max(Math.Abs(min), Math.Abs(max));
                return size < _maxValue && max - min > 1E-12 * size;
            }
            //
            return min > 0 && Math.Log10(min) > -_maxLogarithm && Math.Log10(max) < _maxLogarithm;
        }
        // Moves the limits to the given fractions of the current range
        internal bool GetLimitsAtFractions(double minFraction, double maxFraction, out double min, out double max)
        {
            double range = ScaleMax - ScaleMin;
            min = FromScale(ScaleMin + minFraction * range);
            max = FromScale(ScaleMin + maxFraction * range);
            return AreLimitsValid(min, max);
        }
        public void UpdateAutoLimits(double dataMin, double dataMax)
        {
            if (!MinAuto && !MaxAuto) return;
            //
            double min = _min;
            double max = _max;
            double step = 0;
            if (dataMin > dataMax)
            {
                dataMin = FixedMin ?? (IsLogarithmic ? 1 : 0);
                dataMax = IsLogarithmic ? 10 * dataMin : dataMin + 1;
            }
            bool minAuto = MinAuto && !FixedMin.HasValue;
            if (MinAuto && FixedMin.HasValue) min = FixedMin.Value;
            //
            if (IsLogarithmic)
            {
                if (minAuto) min = Math.Pow(10, Math.Floor(Math.Log10(dataMin) + 1E-9));
                if (MaxAuto) max = Math.Pow(10, Math.Ceiling(Math.Log10(dataMax) - 1E-9));
                if (max <= min)
                {
                    if (MaxAuto) max = 10 * min;
                    else min = max / 10;
                }
            }
            else step = UpdateLinearLimits(dataMin, dataMax, minAuto, ref min, ref max);
            //
            SetLimits(min, max);
            _autoStep = step;
        }
        private double UpdateLinearLimits(double dataMin, double dataMax, bool minAuto, ref double min, ref double max)
        {
            double dataRange = dataMax - dataMin;
            // The space beside the data does not extend the axis over zero
            if (minAuto) min = dataMin < 0 || dataMin - _grace * dataRange >= 0 ? dataMin - _grace * dataRange : dataMin;
            if (MaxAuto) max = dataMax > 0 || dataMax + _grace * dataRange <= 0 ? dataMax + _grace * dataRange : dataMax;
            //
            double size = Math.Max(Math.Abs(min), Math.Abs(max));
            if (max - min <= 1E-12 * size || max <= min)
            {
                double extension = size > 1E-100 ? 0.05 * size : 1;
                if (minAuto && MaxAuto)
                {
                    min -= extension;
                    max += extension;
                }
                else if (MaxAuto) max = min + Math.Max(1, extension);
                else min = max - Math.Max(1, extension);
            }
            if (minAuto && min > 0 && min / (max - min) < _zeroLever) min = 0;
            if (MaxAuto && max < 0 && Math.Abs(max / (max - min)) < _zeroLever) max = 0;
            //
            double step = GetStep(max - min, _targetMajorStepCount);
            if (minAuto) min = step * Math.Floor(min / step + 1E-9);
            if (MaxAuto) max = step * Math.Ceiling(max / step - 1E-9);
            return step;
        }
        // A round step of 1, 2 or 5 times a power of ten
        private static double GetStep(double range, double targetCount)
        {
            double step = range / targetCount;
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(step)));
            int digit = (int)(step / magnitude + 0.5);
            if (digit > 5) digit = 10;
            else if (digit > 2) digit = 5;
            else if (digit > 1) digit = 2;
            return digit * magnitude;
        }
        private static double GetNextStep(double step)
        {
            return GetStep(step * 2.1, 1);
        }
        // The smallest round step that is not below the given value
        private static double GetStepAtLeast(double value)
        {
            if (value <= 0) return 1;
            //
            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
            double normalized = value / magnitude;
            if (normalized <= 1) return magnitude;
            else if (normalized <= 2) return 2 * magnitude;
            else if (normalized <= 5) return 5 * magnitude;
            else return 10 * magnitude;
        }
        // Sets the limits from zero to a value not below the data maximum, for which the labels on the grid lines are round
        public void SetAlignedLimits(double dataMax)
        {
            double fraction = AlignedTo.GetMajorStepFraction();
            if (dataMax <= 0 || fraction <= 0 || fraction >= 1) return;
            //
            SetLimits(0, GetStepAtLeast(dataMax * fraction) / fraction);
        }
        // The fraction of the axis length between two major ticks, without regard to the space the labels need
        private double GetMajorStepFraction()
        {
            double range = ScaleMax - ScaleMin;
            return GetMajorStep(range) / range;
        }
        private double GetMajorStep(double range)
        {
            if (IsLogarithmic) return GetLogarithmicStep(range);
            else if (_autoStep > 0) return _autoStep;
            else return GetStep(range, _targetMajorStepCount);
        }
        private double GetLogarithmicStep(double range)
        {
            if (range >= LogarithmicStep) return LogarithmicStep;
            else if (range >= 1 - 1E-9) return 1;
            else return GetStep(range, _targetMajorStepCount);
        }
        public void Regenerate(CoordinateRange range, Edge edge, PixelLength size, Paint paint, LabelStyle labelStyle)
        {
            int exponent = 0;
            List<Tick> ticks = new List<Tick>();
            if (Visible && size.Length > 0 && ScaleMax > ScaleMin)
            {
                if (AlignedTo != null) AddAlignedTicks(ticks, edge, size.Length, paint, labelStyle);
                else
                {
                    if (!IsLogarithmic) exponent = GetExponent();
                    double step;
                    List<double> positions = GetMajorPositions(edge, size.Length, paint, labelStyle, exponent, out step);
                    foreach (double position in positions)
                        ticks.Add(Tick.Major(position, GetLabel(position, step, exponent)));
                    if (ShowMinorTicks && !IsLogarithmic) AddMinorTicks(ticks, step);
                }
            }
            _ticks = ticks.ToArray();
            //
            if (!Visible) _axis.Label.Text = "";
            else if (exponent == 0) _axis.Label.Text = Title;
            else _axis.Label.Text = Title + " (10^" + exponent.ToString(CultureInfo.InvariantCulture) + ")";
        }
        private List<double> GetMajorPositions(Edge edge, float length, Paint paint, LabelStyle labelStyle, int exponent,
                                               out double step)
        {
            double range = ScaleMax - ScaleMin;
            step = GetMajorStep(range);
            List<double> positions = GetPositions(step);
            while (positions.Count > 2)
            {
                float labelSize = 0;
                foreach (double position in positions)
                {
                    MeasuredText text = labelStyle.Measure(GetLabel(position, step, exponent), paint);
                    labelSize = Math.Max(labelSize, edge.IsHorizontal() ? 1.3F * text.Width : text.Height);
                }
                if (labelSize <= length * step / range) break;
                //
                step = IsLogarithmic && step >= 1 ? step + LogarithmicStep : GetNextStep(step);
                positions = GetPositions(step);
            }
            return positions;
        }
        // The ticks of a logarithmic axis start at the lowest whole decade
        private List<double> GetPositions(double step)
        {
            double min = ScaleMin;
            double max = ScaleMax;
            double tolerance = 1E-9 * (max - min);
            double start;
            if (IsLogarithmic && step >= 1) start = Math.Ceiling(min - tolerance);
            else start = step * Math.Ceiling((min - tolerance) / step);
            //
            List<double> positions = new List<double>();
            for (int i = 0; i < MaxTickCount; i++)
            {
                double position = start + i * step;
                if (position > max + tolerance) break;
                positions.Add(Math.Abs(position) < tolerance ? 0 : position);
            }
            return positions;
        }
        private void AddAlignedTicks(List<Tick> ticks, Edge edge, float length, Paint paint, LabelStyle labelStyle)
        {
            double step;
            double range = AlignedTo.ScaleMax - AlignedTo.ScaleMin;
            foreach (double position in AlignedTo.GetMajorPositions(edge, length, paint, labelStyle, AlignedTo.GetExponent(),
                                                                    out step))
            {
                double value = ScaleMin + (position - AlignedTo.ScaleMin) / range * (ScaleMax - ScaleMin);
                if (Math.Abs(value) < 1E-9 * (ScaleMax - ScaleMin)) value = 0;
                ticks.Add(Tick.Major(value, value.ToString("G4", CultureInfo.CurrentCulture)));
            }
        }
        private void AddMinorTicks(List<Tick> ticks, double majorStep)
        {
            double step = GetStep(majorStep, _targetMinorStepCount);
            foreach (double position in GetPositions(step))
            {
                double majorCount = position / majorStep;
                if (Math.Abs(majorCount - Math.Round(majorCount)) > 1E-6) ticks.Add(Tick.Minor(position));
            }
        }
        // The common power of ten of large and small values, which the title shows instead of the labels
        private int GetExponent()
        {
            if (IsLogarithmic) return 0;
            //
            double size = Math.Max(Math.Abs(_min), Math.Abs(_max));
            if (size < 1E-300) return 0;
            //
            int exponent = (int)Math.Floor(Math.Log10(size));
            if (Math.Abs(exponent) <= 3) return 0;
            else return 3 * (int)Math.Floor(exponent / 3.0);
        }
        private string GetLabel(double position, double step, int exponent)
        {
            if (IsLogarithmic)
            {
                if (step >= 1) return "10" + GetSuperscript((int)Math.Round(position));
                else return Math.Pow(10, position).ToString("G3", CultureInfo.CurrentCulture);
            }
            //
            double factor = Math.Pow(10, exponent);
            int decimals = Math.Max(0, -(int)Math.Floor(Math.Log10(step / factor) + 1E-9));
            return (position / factor).ToString("F" + Math.Min(decimals, 15), CultureInfo.CurrentCulture);
        }
        // Not every font has the raised minus sign
        private static string GetSuperscript(int value)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char digit in value.ToString(CultureInfo.InvariantCulture))
                sb.Append(digit == '-' ? '⁻' : _superscripts[digit - '0']);
            return sb.ToString();
        }
    }
}
