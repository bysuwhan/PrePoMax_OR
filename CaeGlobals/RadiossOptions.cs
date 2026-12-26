using System;

namespace CaeGlobals
{
    // Per-analysis overrides. Zero target time step disables mass scaling.
    [Serializable, PmxType(1036)]
    public sealed class RadiossOptions
    {
        [PmxKey(0)] public string FailureMaterial = "";
        [PmxKey(1)] public double EpsCal = 0.8;
        [PmxKey(2)] public int Idel = 2;
        [PmxKey(3)] public double TargetStep;
        [PmxKey(4)] public double StepFactor = 0.9;
        public const int DefaultIntervals = 121;
        // Compatibility with jobs saved before output scheduling moved to DynamicStep.
        [PmxKey(5)] public int Frames = DefaultIntervals;
        // Retain the storage slot for older PMXOR files. The writer ignores this value.
        [PmxKey(6)] internal double HistoryInterval = 0.0001;
        [PmxKey(7)] public string RigidBody = "";
        [PmxKey(8)] public string Components = "FX,FY,MZ";
        [PmxKey(9)] public string HistoryName = "Reaction";
        [PmxKey(10)] public bool DeletionTime = true;
    }
}
