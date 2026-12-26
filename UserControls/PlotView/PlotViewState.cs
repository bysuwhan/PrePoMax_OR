// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

namespace UserControls
{
    // The limits of the axes of a plot view before a zoom or a pan
    internal class PlotViewState
    {
        // Variables                                                                                                                
        private readonly PlotAxis[] _axes;
        private readonly double[] _min;
        private readonly double[] _max;
        private readonly double[] _autoStep;
        private readonly bool[] _minAuto;
        private readonly bool[] _maxAuto;


        // Properties                                                                                                               
        public bool IsPan { get; private set; }


        // Constructors                                                                                                             
        public PlotViewState(PlotAxis[] axes, bool isPan)
        {
            _axes = axes;
            _min = new double[axes.Length];
            _max = new double[axes.Length];
            _autoStep = new double[axes.Length];
            _minAuto = new bool[axes.Length];
            _maxAuto = new bool[axes.Length];
            for (int i = 0; i < axes.Length; i++)
            {
                _min[i] = axes[i].Min;
                _max[i] = axes[i].Max;
                _autoStep[i] = axes[i].AutoStep;
                _minAuto[i] = axes[i].MinAuto;
                _maxAuto[i] = axes[i].MaxAuto;
            }
            IsPan = isPan;
        }


        // Methods                                                                                                                  
        public void Restore()
        {
            for (int i = 0; i < _axes.Length; i++)
            {
                _axes[i].SetLimits(_min[i], _max[i]);
                _axes[i].AutoStep = _autoStep[i];
                _axes[i].MinAuto = _minAuto[i];
                _axes[i].MaxAuto = _maxAuto[i];
            }
        }
    }
}
