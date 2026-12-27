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
using CaeGlobals;
using CaeModel;

namespace FileInOut.Input
{
    internal class InpBoundaryData : InpConditionData
    {
        // Variables                                                                                                                
        private Type _type;
        private readonly InpNodeRegion _region;
        private readonly List<string> _ranges;
        private readonly double[] _values;


        // Properties                                                                                                               
        public Type Type { get { return _type; } }
        public InpNodeRegion Region { get { return _region; } }
        public List<string> Ranges { get { return _ranges; } }
        // NaN is a free and infinity a fixed degree of freedom
        public double[] Values { get { return _values; } }
        public double Temperature { get; set; }
        public int StepNumber { get; set; }
        public double PhaseDeg { get; set; }
        public bool IsBeforeSteps { get; set; }
        public string Signature { get { return _type.Name + "|" + string.Join("|", _values) + "|" + Temperature; } }
        // The directions in which an earlier boundary condition gave the values this one starts from
        public bool[] AreReachedTaken { get; }


        // Constructors                                                                                                             
        public InpBoundaryData(Type type, InpNodeRegion region)
        {
            _type = type;
            _region = region;
            _ranges = new List<string>();
            _values = Enumerable.Repeat(double.NaN, 6).ToArray();
            Reached = new double[6];
            AreReachedTaken = new bool[6];
        }


        // Methods                                                                                                                  
        public void DetectFixed(bool twoD)
        {
            if (_type != typeof(DisplacementRotation) || _values.Any(value => !double.IsNaN(value) && value != 0)) return;
            //
            string ranges = string.Join(";", _ranges);
            if (twoD)
            {
                if (ranges == "1-2" || ranges == "1-2;R3-3") _type = typeof(FixedBC);
            }
            else if (ranges == "1-6" || ranges == "1-3;R1-3") _type = typeof(FixedBC);
        }
        // The solver removes also the mark of a submodel boundary condition, its nodes are fixed from then on
        public void SetToZero()
        {
            if (_type == typeof(SubmodelBC)) _type = typeof(DisplacementRotation);
            for (int i = 0; i < _values.Length; i++)
            {
                if (!double.IsNaN(_values[i]) && !double.IsInfinity(_values[i])) _values[i] = 0;
            }
            Temperature = 0;
            PhaseDeg = 0;
        }
        public string GetBaseName()
        {
            // The numbers of the boundary conditions of a step do not depend on those given before the steps
            string name = IsBeforeSteps ? "Model_" : "";
            if (_type == typeof(TemperatureBC)) return name + "Temperature";
            else if (_type == typeof(SubmodelBC)) return name + "Submodel";
            else return name + "Displacement_rotation";
        }
        public void TakeReached(InpBoundaryData previous)
        {
            if (!_region.NodeIds.All(previous.Region.NodeIds.Contains)) return;
            for (int i = 0; i < _values.Length; i++)
            {
                if (_type == typeof(TemperatureBC) || !double.IsNaN(previous.Values[i])) AreReachedTaken[i] = true;
            }
        }
        public void SetReached(InpBoundaryData previous, bool isSameRegion)
        {
            for (int i = 0; i < _values.Length; i++)
            {
                if (_type != typeof(TemperatureBC) && (double.IsNaN(_values[i]) || double.IsNaN(previous.Values[i]))) continue;
                Reached[i] = isSameRegion ? previous.Reached[i] : double.NaN;
            }
        }
        public bool RemoveValues(InpBoundaryData boundary)
        {
            if (_type == typeof(TemperatureBC)) return true;
            //
            for (int i = 0; i < _values.Length; i++)
            {
                if (double.IsNaN(boundary.Values[i]) || double.IsNaN(_values[i])) continue;
                _values[i] = double.NaN;
                if (_type == typeof(FixedBC)) _type = typeof(DisplacementRotation);
            }
            return _values.All(double.IsNaN);
        }
        public BoundaryCondition Create(bool twoD, bool complex)
        {
            BoundaryCondition boundaryCondition;
            if (_type == typeof(TemperatureBC))
                boundaryCondition = new TemperatureBC(Name, _region.Name, _region.Type, Temperature, twoD);
            else if (_type == typeof(FixedBC)) boundaryCondition = new FixedBC(Name, _region.Name, _region.Type, twoD);
            else if (_type == typeof(SubmodelBC))
            {
                SubmodelBC submodel = new SubmodelBC(Name, _region.Name, _region.Type, twoD);
                submodel.StepNumber.SetEquationFromValue(StepNumber);
                submodel.U1 = !double.IsNaN(_values[0]);
                submodel.U2 = !double.IsNaN(_values[1]);
                submodel.U3 = !double.IsNaN(_values[2]);
                submodel.UR1 = !double.IsNaN(_values[3]);
                submodel.UR2 = !double.IsNaN(_values[4]);
                submodel.UR3 = !double.IsNaN(_values[5]);
                boundaryCondition = submodel;
            }
            else
            {
                DisplacementRotation displacement = new DisplacementRotation(Name, _region.Name, _region.Type, twoD, complex,
                                                                             PhaseDeg);
                displacement.U1.SetEquationFromValue(_values[0]);
                displacement.U2.SetEquationFromValue(_values[1]);
                if (!twoD)
                {
                    displacement.U3.SetEquationFromValue(_values[2]);
                    displacement.UR1.SetEquationFromValue(_values[3]);
                    displacement.UR2.SetEquationFromValue(_values[4]);
                }
                displacement.UR3.SetEquationFromValue(_values[5]);
                boundaryCondition = displacement;
            }
            if (AmplitudeName != null) boundaryCondition.AmplitudeName = AmplitudeName;
            return boundaryCondition;
        }
    }
}
