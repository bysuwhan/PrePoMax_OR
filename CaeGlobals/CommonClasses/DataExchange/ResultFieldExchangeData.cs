// PrePoMax - Copyright (C) 2016-2026 Matej Borovinsek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.

using System;

namespace CaeGlobals
{
    [PmxType(1004)]
    public enum ResultFieldTypeEnum
    {
        None,
        Vector,
        SymmetricTensor
    }

    [PmxType(1005)]
    public enum ResultFieldValueModeEnum
    {
        Direct,
        ComplexMagnitude,
        ComplexPhase
    }

    /// <summary>
    /// Complete nodal field data required to reconstruct a selected, direction-dependent
    /// result component after display-only geometry transformations.
    /// </summary>
    [PmxType(1006)]
    public class ResultFieldExchangeData
    {
        [PmxKey(0)] public ResultFieldTypeEnum Type;
        [PmxKey(1)] public ResultFieldValueModeEnum ValueMode;
        [PmxKey(2)] public int ComponentIndex;
        [PmxKey(3)] public float[][] ComponentValues;
        [PmxKey(4)] public float[][] ImaginaryComponentValues;
        [PmxKey(5)] public float ScaleFactor;


        public ResultFieldExchangeData()
        {
            Type = ResultFieldTypeEnum.None;
            ValueMode = ResultFieldValueModeEnum.Direct;
            ComponentIndex = -1;
            ComponentValues = null;
            ImaginaryComponentValues = null;
            ScaleFactor = 1;
        }

        public ResultFieldExchangeData(ResultFieldExchangeData source, bool copyValues)
            : this()
        {
            if (source == null) return;
            //
            Type = source.Type;
            ValueMode = source.ValueMode;
            ComponentIndex = source.ComponentIndex;
            ComponentValues = copyValues ? Copy(source.ComponentValues) : source.ComponentValues;
            ImaginaryComponentValues = copyValues ? Copy(source.ImaginaryComponentValues) :
                                                     source.ImaginaryComponentValues;
            ScaleFactor = source.ScaleFactor;
        }


        public ResultFieldExchangeData DeepCopy()
        {
            return new ResultFieldExchangeData(this, true);
        }

        public ResultFieldExchangeData WithScaleFactor(float scaleFactor)
        {
            ResultFieldExchangeData scaled = new ResultFieldExchangeData(this, false);
            scaled.ScaleFactor *= scaleFactor;
            return scaled;
        }

        public int GetNumberOfValues()
        {
            if (ComponentValues == null || ComponentValues.Length == 0 || ComponentValues[0] == null) return 0;
            return ComponentValues[0].Length;
        }

        public bool IsValid()
        {
            int componentCount = Type == ResultFieldTypeEnum.Vector ? 3 :
                                 Type == ResultFieldTypeEnum.SymmetricTensor ? 6 : 0;
            if (componentCount == 0 || ComponentIndex < 0 || ComponentIndex >= componentCount ||
                ComponentValues == null || ComponentValues.Length != componentCount) return false;
            //
            int valueCount = -1;
            for (int i = 0; i < ComponentValues.Length; i++)
            {
                if (ComponentValues[i] == null) return false;
                if (valueCount < 0) valueCount = ComponentValues[i].Length;
                else if (ComponentValues[i].Length != valueCount) return false;
            }
            //
            if (ValueMode == ResultFieldValueModeEnum.ComplexMagnitude ||
                ValueMode == ResultFieldValueModeEnum.ComplexPhase)
            {
                if (ImaginaryComponentValues == null || ImaginaryComponentValues.Length != componentCount) return false;
                for (int i = 0; i < ImaginaryComponentValues.Length; i++)
                {
                    if (ImaginaryComponentValues[i] == null || ImaginaryComponentValues[i].Length != valueCount)
                        return false;
                }
            }
            return true;
        }

        public float[] GetTransformedValues(double[] transformation)
        {
            if (!IsValid()) return null;
            float[] values = new float[GetNumberOfValues()];
            TransformValues(transformation, null, 0, values, out _, out _, out _, out _);
            return values;
        }
        public float[] GetInterpolatedValues(double[] transformation, ResultFieldExchangeData next, float weight)
        {
            if (weight <= 0) return GetTransformedValues(transformation);
            if (weight >= 1) return next?.GetTransformedValues(transformation);
            if (next == null || !next.IsValid() || !IsValid() || GetNumberOfValues() != next.GetNumberOfValues()) return null;
            float[] values = new float[GetNumberOfValues()];
            TransformValues(transformation, next, weight, values, out _, out _, out _, out _);
            return values;
        }
        public bool TryGetTransformedRange(double[] transformation, out float min, out float max)
        {
            return TryGetTransformedExtremes(transformation, null, 0, out min, out max, out _, out _);
        }
        public bool TryGetTransformedExtremes(double[] transformation, ResultFieldExchangeData next, float weight,
                                               out float min, out float max, out int minIndex, out int maxIndex)
        {
            minIndex = maxIndex = -1;
            min = float.MaxValue;
            max = -float.MaxValue;
            if (weight <= 0) next = null;
            else if (next == null || !next.IsValid() || GetNumberOfValues() != next.GetNumberOfValues()) return false;
            if (weight >= 1)
                return next.TryGetTransformedExtremes(transformation, null, 0, out min, out max, out minIndex, out maxIndex);
            if (!IsValid()) return false;
            TransformValues(transformation, next, weight, null, out min, out max, out minIndex, out maxIndex);
            return minIndex >= 0;
        }
        private void TransformValues(double[] transformation, ResultFieldExchangeData next, float weight, float[] values,
                                     out float min, out float max, out int minIndex, out int maxIndex)
        {
            if (transformation == null || transformation.Length != 9)
                throw new ArgumentException("A 3 x 3 row-major transformation matrix is required.", nameof(transformation));
            //
            Span<double> weights = stackalloc double[Type == ResultFieldTypeEnum.Vector ? 3 : 7];
            GetComponentWeights(transformation, weights);
            Span<double> nextWeights = stackalloc double[next?.Type == ResultFieldTypeEnum.Vector ? 3 : 7];
            if (next != null) next.GetComponentWeights(transformation, nextWeights);
            minIndex = maxIndex = -1;
            float low = float.PositiveInfinity;
            float high = float.NegativeInfinity;
            int count = GetNumberOfValues();
            for (int i = 0; i < count; i++)
            {
                // Blend the displayed scalars. Blending components first can erase a small shear under
                // pressure and does not commute with the magnitude or phase of a complex component.
                float value = GetValue(i, weights);
                if (next != null) value = (1 - weight) * value + weight * next.GetValue(i, nextWeights);
                if (values != null) values[i] = value;
                else if (float.IsFinite(value))
                {
                    if (value < low)
                    {
                        low = value;
                        minIndex = i;
                    }
                    if (value > high)
                    {
                        high = value;
                        maxIndex = i;
                    }
                }
            }
            min = minIndex >= 0 ? low : float.MaxValue;
            max = maxIndex >= 0 ? high : -float.MaxValue;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        private float GetValue(int index, ReadOnlySpan<double> weights)
        {
            double value = GetTransformedComponent(ComponentValues, index, weights);
            if (ValueMode != ResultFieldValueModeEnum.Direct)
            {
                double imaginary = GetTransformedComponent(ImaginaryComponentValues, index, weights);
                if (ValueMode == ResultFieldValueModeEnum.ComplexMagnitude) value = Tools.GetComplexMagnitude(value, imaginary);
                else value = Tools.GetComplexPhaseDeg(value, imaginary);
            }
            return (float)(ScaleFactor * value);
        }

        public static double[] IdentityTransformation()
        {
            return new double[] { 1, 0, 0,
                                  0, 1, 0,
                                  0, 0, 1 };
        }

        public static double[] MultiplyTransformations(double[] left, double[] right)
        {
            if (left == null || right == null || left.Length != 9 || right.Length != 9)
                throw new ArgumentException("Two 3 x 3 row-major transformation matrices are required.");
            //
            double[] result = new double[9];
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    double value = 0;
                    for (int i = 0; i < 3; i++) value += left[3 * row + i] * right[3 * i + column];
                    result[3 * row + column] = value;
                }
            }
            return result;
        }


        private void GetComponentWeights(double[] transformation, Span<double> weights)
        {
            if (Type == ResultFieldTypeEnum.Vector)
            {
                transformation.AsSpan(3 * ComponentIndex, 3).CopyTo(weights);
                return;
            }
            // One entry of Q T Q-transpose, in the order 11, 22, 33, 12, 23, 13.
            GetTensorIndices(ComponentIndex, out int row, out int column);
            ReadOnlySpan<double> a = transformation.AsSpan(3 * row, 3);
            ReadOnlySpan<double> b = transformation.AsSpan(3 * column, 3);
            weights[0] = a[0] * b[0];
            weights[1] = a[1] * b[1];
            weights[2] = a[2] * b[2];
            weights[3] = a[0] * b[1] + a[1] * b[0];
            weights[4] = a[1] * b[2] + a[2] * b[1];
            weights[5] = a[0] * b[2] + a[2] * b[0];
            // A sequence of rotations or reflections can accumulate roundoff in the dot product.
            double dot = weights[0] + weights[1] + weights[2];
            double target = row == column ? 1 : 0;
            weights[6] = Math.Abs(dot - target) < 1E-12 ? target : dot;
        }
        private static double GetTransformedComponent(float[][] components, int i, ReadOnlySpan<double> weights)
        {
            double x = components[0][i];
            double y = components[1][i];
            double z = components[2][i];
            if (weights.Length == 3) return weights[0] * x + weights[1] * y + weights[2] * z;
            // Keep the pressure outside the projection so that it cannot hide or create a small shear.
            double shift = Math.Abs(x) < Math.Abs(y) ? x : y;
            if (Math.Abs(z) < Math.Abs(shift)) shift = z;
            double normal = weights[0] * (x - shift) + weights[1] * (y - shift) + weights[2] * (z - shift);
            double shear = weights[3] * components[3][i] + weights[4] * components[4][i] + weights[5] * components[5][i];
            return weights[6] * shift + (normal + shear);
        }

        private static void GetTensorIndices(int componentIndex, out int row, out int column)
        {
            if (componentIndex == 0) { row = 0; column = 0; }
            else if (componentIndex == 1) { row = 1; column = 1; }
            else if (componentIndex == 2) { row = 2; column = 2; }
            else if (componentIndex == 3) { row = 0; column = 1; }
            else if (componentIndex == 4) { row = 1; column = 2; }
            else if (componentIndex == 5) { row = 0; column = 2; }
            else throw new NotSupportedException();
        }

        private static float[][] Copy(float[][] values)
        {
            if (values == null) return null;
            float[][] copy = new float[values.Length][];
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] != null) copy[i] = (float[])values[i].Clone();
            }
            return copy;
        }
    }
}
