// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using ZedGraph;

namespace UserControls
{
    // A curve of an XY plot
    public class XYPlotCurve
    {
        // Variables                                                                                                                
        private readonly double[] _xValues;
        private readonly double[] _yValues;
        private readonly XYPlotCurveSettings _settings;


        // Properties                                                                                                               
        public string Name { get { return _settings.Name; } }
        public double[] XValues { get { return _xValues; } }
        public double[] YValues { get { return _yValues; } }
        public int Count { get { return _xValues.Length; } }
        public XYPlotCurveSettings Settings { get { return _settings; } }
        internal LineItem LineItem { get; set; }


        // Constructors                                                                                                             
        public XYPlotCurve(double[] xValues, double[] yValues, XYPlotCurveSettings settings)
        {
            _xValues = xValues;
            _yValues = yValues;
            _settings = settings;
        }
    }
}
