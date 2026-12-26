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
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel;
using CaeGlobals;
using CaeModel;
using DynamicTypeDescriptor;

namespace PrePoMax
{
    [PmxType(10428)]
    public class ViewDynamicStep : ViewStaticStep
    {
        // Variables                                                                                                                
        [PmxKey(0)] protected DynamicStep _dynamicStep;


        // Properties                                                                                                               
        [NonSerialized] private bool _massScaling;
        [NonSerialized] private double _minimumStep;

        [Category("Time increments"), Id(1, 3)]
        [OrderedDisplayName(0, 10, "Time step control")]
        [Description("Automatic calculation uses the stable time step. Mass scaling adds mass to maintain a minimum time step.")]
        [RefreshProperties(RefreshProperties.All)]
        public bool MassScaling
        {
            get => _massScaling;
            set
            {
                _massScaling = value;
                _dynamicStep.TargetStep = value ? _minimumStep : 0;
                UpdateVisibility();
            }
        }

        [Category("Time increments"), Id(2, 3)]
        [OrderedDisplayName(1, 10, "Time step scale factor")]
        [Description("Multiplier for the stable time step. The default is 0.9.")]
        [TypeConverter(typeof(StringDoubleConverter))]
        public double StepFactor
        {
            get => _dynamicStep.StepFactor;
            set => _dynamicStep.StepFactor = value;
        }

        [Category("Time increments"), Id(3, 3)]
        [OrderedDisplayName(2, 10, "Minimum time increment")]
        [Description("Enter a positive minimum time step. Check the added mass after running.")]
        [TypeConverter(typeof(StringTimeConverter))]
        public double MinimumStep
        {
            get => _minimumStep;
            set
            {
                if (!double.IsFinite(value) || value <= 0)
                    throw new CaeException(UiText.Get("The mass scaling time step must be positive."));
                _minimumStep = value;
                if (_massScaling) _dynamicStep.TargetStep = value;
            }
        }

        [Category("Results"), Id(0, 10)]
        [OrderedDisplayName(0, 11, "Output mode")]
        [Description("CalculiX uses the increment frequency. OpenRadioss uses time or equal intervals. In increment mode OpenRadioss keeps the previous job setting or defaults to 121 intervals.")]
        [RefreshProperties(RefreshProperties.All)]
        public StepOutputMode OutputMode
        {
            get => _dynamicStep.OutputMode;
            set
            {
                _dynamicStep.OutputMode = value;
                UpdateVisibility();
            }
        }

        [Category("Results"), Id(2, 10)]
        [OrderedDisplayName(1, 10, "Time interval")]
        [Description("Time between OpenRadioss field outputs. History is recorded every solver cycle.")]
        [TypeConverter(typeof(StringTimeConverter))]
        public double OutputTimeInterval
        {
            get => _dynamicStep.OutputTimeInterval;
            set => _dynamicStep.OutputTimeInterval = value;
        }

        [Category("Results"), Id(3, 10)]
        [OrderedDisplayName(1, 10, "Number of intervals")]
        [Description("Divide the step duration into this many equal intervals for OpenRadioss field output.")]
        public int OutputIntervals
        {
            get => _dynamicStep.OutputIntervals;
            set => _dynamicStep.OutputIntervals = value;
        }

        [CategoryAttribute("Data")]
        [OrderedDisplayName(4, 10, "Alpha")]
        [DescriptionAttribute("Enter the value between -1/3 and 0 to control the dissipation of the high frequency response " +
                              "(numerical damping).")]
        [TypeConverter(typeof(StringDoubleConverter))]
        [Id(5, 1)]
        public double Alpha { get { return _dynamicStep.Alpha; } set { _dynamicStep.Alpha = value; } }
        //
        [CategoryAttribute("Data")]
        [OrderedDisplayName(5, 10, "Solution procedure")]
        [DescriptionAttribute("Select the solution procedure for structural/fluid computations.")]
        [Id(6, 1)]
        public SolutionProcedureEnum SolutionProcedure
        {
            get { return _dynamicStep.SolutionProcedure; }
            set { _dynamicStep.SolutionProcedure = value; }
        }
        //
        [CategoryAttribute("Data")]
        [OrderedDisplayName(6, 10, "Relative to absolute")]
        [DescriptionAttribute("Set to yes if in the previous step the coordinate system was attached to a rotating system and " + 
                              "the coordinate system in the present dynamic step should be absolute.")]
        [Id(7, 1)]
        public bool RelativeToAbsolute
        {
            get { return _dynamicStep.RelativeToAbsolute; }
            set { _dynamicStep.RelativeToAbsolute = value; }
        }
        //
        [CategoryAttribute("Damping")]
        [OrderedDisplayName(0, 10, "Damping type")]
        [DescriptionAttribute("Select the damping type.")]
        [Id(1, 2)]
        public DampingTypeEnum DampingType
        {
            get { return _dynamicStep.Damping.DampingType; }
            set
            {
                _dynamicStep.Damping.DampingType = value;
                UpdateVisibility();
            }
        }
        //
        [CategoryAttribute("Damping")]
        [OrderedDisplayName(1, 10, "Alpha")]
        [DescriptionAttribute("Mass-proportional damping coefficient of the Rayleigh damping.")]
        [TypeConverter(typeof(StringReciprocalTimeConverter))]
        [Id(2, 2)]
        [EquationProperty("Damping.Alpha")]
        public double AlphaRayleigh { get { return _dynamicStep.Damping.Alpha; } set { _dynamicStep.Damping.Alpha = value; } }
        //
        [CategoryAttribute("Damping")]
        [OrderedDisplayName(2, 10, "Beta")]
        [DescriptionAttribute("Stiffness-proportional damping coefficient of the Rayleigh damping.")]
        [TypeConverter(typeof(StringTimeConverter))]
        [Id(3, 2)]
        [EquationProperty("Damping.Beta")]
        public double BetaRayleigh { get { return _dynamicStep.Damping.Beta; } set { _dynamicStep.Damping.Beta = value; } }


        // Constructors                                                                                                             
        public ViewDynamicStep(DynamicStep step, bool installProvider = true)
            : base(step, false)
        {
            _dynamicStep = step;
            _minimumStep = step.TargetStep;
            _massScaling = _minimumStep > 0;
            //
            if (installProvider)
            {
                InstallProvider();
                UpdateVisibility();
            }
        }


        // Methods
        public override Step GetBase()
        {
            return _dynamicStep;
        }
        public override void InstallProvider()
        {
            base.InstallProvider();
            //
            _dctd.RenameBooleanPropertyToOnOff(nameof(RelativeToAbsolute));
            var outputMode = _dctd.GetProperty(nameof(OutputMode));
            if (_dynamicStep.OpenRadioss)
            {
                _dctd.RenameBooleanProperty(nameof(MassScaling), UiText.Get("Mass scaling"), UiText.Get("Automatic calculation"));
                outputMode.RemoveStandardValues(new HashSet<string> { nameof(StepOutputMode.Increments) });
                _dctd.GetProperty(nameof(TimePeriod)).SetCategory("Data");
                outputMode.SetDescription(UiText.Get(
                    "Choose the animation output interval. History is recorded every solver cycle."));
            }
            foreach (var item in outputMode.StatandardValues)
            {
                if (_dynamicStep.OpenRadioss)
                {
                    item.DisplayName = UiText.Get((StepOutputMode)item.Value == StepOutputMode.TimeInterval
                        ? "Time interval" : "Equal intervals");
                    continue;
                }
                item.DisplayName = UiText.Get((StepOutputMode)item.Value switch
                {
                    StepOutputMode.Increments => "Increment interval (CalculiX)",
                    StepOutputMode.TimeInterval => "Time interval (OpenRadioss)",
                    StepOutputMode.EqualIntervals => "Equal intervals (OpenRadioss)",
                    _ => throw new NotSupportedException()
                });
            }
        }
        public override void UpdateVisibility()
        {
            if (_dynamicStep.OpenRadioss)
            {
                foreach (CustomPropertyDescriptor property in _dctd.GetProperties())
                {
                    property.SetIsBrowsable(property.Name switch
                    {
                        nameof(Name) or nameof(TimePeriod) or nameof(OutputMode) => true,
                        nameof(MassScaling) or nameof(StepFactor) => true,
                        nameof(MinimumStep) => MassScaling,
                        nameof(OutputIntervals) => OutputMode == StepOutputMode.EqualIntervals,
                        nameof(OutputTimeInterval) => OutputMode == StepOutputMode.TimeInterval,
                        _ => false
                    });
                }
                return;
            }
            base.UpdateVisibility();
            _dctd.GetProperty(nameof(MassScaling)).SetIsBrowsable(false);
            _dctd.GetProperty(nameof(StepFactor)).SetIsBrowsable(false);
            _dctd.GetProperty(nameof(MinimumStep)).SetIsBrowsable(false);
            //
            bool explicitStep = SolutionProcedure == SolutionProcedureEnum.ExplicitExplicit;
            _dctd.GetProperty(nameof(OutputMode)).SetIsBrowsable(explicitStep);
            _dctd.GetProperty(nameof(OutputFrequency)).SetIsBrowsable(!explicitStep || OutputMode == StepOutputMode.Increments);
            _dctd.GetProperty(nameof(OutputTimeInterval)).SetIsBrowsable(explicitStep && OutputMode == StepOutputMode.TimeInterval);
            _dctd.GetProperty(nameof(OutputIntervals)).SetIsBrowsable(explicitStep && OutputMode == StepOutputMode.EqualIntervals);
            //
            bool browsable = _dynamicStep.Damping.DampingType == DampingTypeEnum.Rayleigh;
            _dctd.GetProperty(nameof(AlphaRayleigh)).SetIsBrowsable(browsable);
            _dctd.GetProperty(nameof(BetaRayleigh)).SetIsBrowsable(browsable);
        }

    }
}
