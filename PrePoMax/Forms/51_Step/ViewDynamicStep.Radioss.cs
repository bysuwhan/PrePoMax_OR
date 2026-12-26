// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeModel;
using DynamicTypeDescriptor;
using System;
using System.Collections.Generic;
using System.ComponentModel;

namespace PrePoMax
{
    public partial class ViewDynamicStep
    {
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

        [NonSerialized] private RadiossTiming _timing;
        [NonSerialized] private CaeJob.RadiossSample _sample;
        [NonSerialized] private string _benchmarkJob;

        public void SetBenchmark(RadiossTiming timing, string analysis, CaeJob.RadiossParallel plan)
        {
            _timing = timing;
            _sample = Array.Find(timing.Samples, row => row.Plan == plan);
            _benchmarkJob = analysis + " · " + plan.Mode + " " + plan;
        }

        internal void LoadBenchmark(Controller controller)
        {
            _timing = null;
            _sample = null;
            _benchmarkJob = null;
            if (!_dynamicStep.OpenRadioss || !System.IO.Directory.Exists(RadiossTiming.Folder)) return;
            DateTime newest = DateTime.MinValue;
            foreach (var job in BenchmarkJob.Choices(controller))
            {
                try
                {
                    string path = job.CacheFile(controller.Model);
                    var timing = RadiossTiming.Load(path);
                    if (timing == null) continue;
                    var date = System.IO.File.GetLastWriteTimeUtc(path);
                    if (date <= newest) continue;
                    newest = date;
                    SetBenchmark(timing, job.Name, job.Plan);
                }
                // An incomplete model or unavailable solver must not prevent step editing.
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
            }
        }

        [Category("Benchmark"), Id(1, 11)]
        [OrderedDisplayName(0, 2, "Analysis")]
        [Description("Uses the current OpenRadioss parallel mode and count.")]
        [ReadOnly(true)]
        public string TimingSource => _benchmarkJob ?? "—";

        [Category("Benchmark"), Id(2, 11)]
        [OrderedDisplayName(1, 2, "Estimated runtime")]
        [Description("Estimated from the initial cycles, time increments and field outputs. Contact and failure can change the runtime. Run Tools > Benchmark again after model changes.")]
        [ReadOnly(true)]
        public string EstimatedRuntime
        {
            get
            {
                if (_timing == null) return UiText.Get("Run Tools > Benchmark");
                if (_sample == null) return UiText.Get("Combination not measured");
                if (MassScaling && MinimumStep <= 0) return "—";
                return "≈ " + RadiossTiming.Duration(_timing.Estimate(_dynamicStep, _sample));
            }
        }

        private void ConfigureOutputMode()
        {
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

        private void UpdateRadiossVisibility()
        {
            foreach (CustomPropertyDescriptor property in _dctd.GetProperties())
            {
                property.SetIsBrowsable(property.Name switch
                {
                    nameof(TimingSource) or nameof(EstimatedRuntime) => true,
                    nameof(Name) or nameof(TimePeriod) or nameof(OutputMode) => true,
                    nameof(MassScaling) or nameof(StepFactor) => true,
                    nameof(MinimumStep) => MassScaling,
                    nameof(OutputIntervals) => OutputMode == StepOutputMode.EqualIntervals,
                    nameof(OutputTimeInterval) => OutputMode == StepOutputMode.TimeInterval,
                    _ => false
                });
            }
        }

        private void UpdateOutputVisibility()
        {
            _dctd.GetProperty(nameof(TimingSource)).SetIsBrowsable(false);
            _dctd.GetProperty(nameof(EstimatedRuntime)).SetIsBrowsable(false);
            _dctd.GetProperty(nameof(MassScaling)).SetIsBrowsable(false);
            _dctd.GetProperty(nameof(StepFactor)).SetIsBrowsable(false);
            _dctd.GetProperty(nameof(MinimumStep)).SetIsBrowsable(false);
            //
            bool explicitStep = SolutionProcedure == SolutionProcedureEnum.ExplicitExplicit;
            _dctd.GetProperty(nameof(OutputMode)).SetIsBrowsable(explicitStep);
            _dctd.GetProperty(nameof(OutputFrequency)).SetIsBrowsable(!explicitStep || OutputMode == StepOutputMode.Increments);
            _dctd.GetProperty(nameof(OutputTimeInterval)).SetIsBrowsable(explicitStep && OutputMode == StepOutputMode.TimeInterval);
            _dctd.GetProperty(nameof(OutputIntervals)).SetIsBrowsable(explicitStep && OutputMode == StepOutputMode.EqualIntervals);
        }
    }
}
