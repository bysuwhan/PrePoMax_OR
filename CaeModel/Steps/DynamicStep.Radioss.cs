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

namespace CaeModel
{
    public partial class DynamicStep
    {
        [PmxKey(4)] private StepOutputMode _outputMode;
        [PmxKey(5)] private double _outputTimeInterval;
        [PmxKey(6)] private int _outputIntervals;
        [PmxKey(7)] private bool _openRadioss;
        [PmxKey(8)] private double _stepFactor;
        [PmxKey(9)] private double _targetStep;

        // Older projects store time controls on each job. Zero factor marks an unmigrated step.
        public bool HasStepTimeControl => OpenRadioss && _stepFactor != 0;
        public double StepFactor
        {
            get => _stepFactor == 0 ? 0.9 : _stepFactor;
            set
            {
                if (!double.IsFinite(value) || value <= 0 || value > 1)
                    throw new CaeException(UiText.Get("Enter a time step scale factor greater than 0 and at most 1."));
                _stepFactor = value;
            }
        }
        public double TargetStep
        {
            get => _targetStep;
            set
            {
                if (!double.IsFinite(value) || value < 0)
                    throw new CaeException(UiText.Get("The mass scaling time step must be positive."));
                _targetStep = value;
                if (_stepFactor == 0) StepFactor = 0.9;
            }
        }

        // Keep the existing dynamic step type for mesh, boundary conditions and legacy PMX files.
        public bool OpenRadioss => _openRadioss;

        public static DynamicStep CreateOpenRadioss(string name)
        {
            return new DynamicStep(name, false)
            {
                _openRadioss = true,
                StepFactor = 0.9,
                Nlgeom = true,
                SolutionProcedure = SolutionProcedureEnum.ExplicitExplicit,
                OutputMode = StepOutputMode.EqualIntervals
            };
        }

        public void ValidateOpenRadioss()
        {
            if (!OpenRadioss) return;
            if (SolutionProcedure != SolutionProcedureEnum.ExplicitExplicit || Damping.DampingType != DampingTypeEnum.Off ||
                !double.IsFinite(TimePeriod) || TimePeriod <= 0)
                throw new CaeException(UiText.Get("Use Explicit/Explicit with a positive duration and no damping."));
            if (OutputMode is not (StepOutputMode.EqualIntervals or StepOutputMode.TimeInterval))
                throw new CaeException(UiText.Get("Choose equal intervals or a time interval for OpenRadioss."));
        }

        public StepOutputMode OutputMode
        {
            get => _outputMode;
            set
            {
                if (value == StepOutputMode.TimeInterval && _outputTimeInterval == 0)
                    OutputTimeInterval = TimePeriod / OutputIntervals;
                _outputMode = value;
            }
        }
        public double OutputTimeInterval
        {
            get => _outputTimeInterval;
            set
            {
                if (!double.IsFinite(value) || value <= 0)
                    throw new CaeException("Output time interval must be positive.");
                _outputTimeInterval = value;
            }
        }
        public int OutputIntervals
        {
            get => _outputIntervals == 0 ? RadiossOptions.DefaultIntervals : _outputIntervals;
            set
            {
                if (value <= 0) throw new CaeException("Number of output intervals must be positive.");
                _outputIntervals = value;
            }
        }
    }
}
