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
using CaeMesh;
using CaeGlobals;
using System.Runtime.Serialization;

namespace CaeModel
{
    [PmxType(3255)]
    public partial class CentrifLoad : Load
    {
        // Variables                                                                                                                
        [PmxKey(0)] private string _regionName;
        [PmxKey(1)] private RegionTypeEnum _regionType;
        [PmxKey(2)] private EquationContainer _x;
        [PmxKey(3)] private EquationContainer _y;
        [PmxKey(4)] private EquationContainer _z;
        [PmxKey(5)] private EquationContainer _n1;
        [PmxKey(6)] private EquationContainer _n2;
        [PmxKey(7)] private EquationContainer _n3;
        [PmxKey(8)] private EquationContainer _rotationalSpeed;
        [PmxKey(9)] private bool _axisymmetric;


        // Properties                                                                                                               
        public override string RegionName { get { return _regionName; } set { _regionName = value; } }
        public override RegionTypeEnum RegionType { get { return _regionType; } set { _regionType = value; } }
        public EquationContainer X { get { return _x; } set { SetX(value); } }
        public EquationContainer Y { get { return _y; } set { SetY(value); } }
        public EquationContainer Z { get { return _z; } set { SetZ(value); } }
        public EquationContainer N1 { get { return _n1; } set { SetN1(value); } }
        public EquationContainer N2 { get { return _n2; } set { SetN2(value); } }
        public EquationContainer N3 { get { return _n3; } set { SetN3(value); } }
        public double RotationalSpeed2 { get { return Math.Pow(_rotationalSpeed.Value, 2); } }
        public EquationContainer RotationalSpeed { get { return _rotationalSpeed; } set { SetRotationalSpeed(value); } }
        public bool Axisymmetric
        {
            get { return _axisymmetric; }
            set
            {
                if (_axisymmetric != value)
                {
                    _axisymmetric = value;
                    //
                    X = _x;     // account for axisymmetric
                    Y = _y;     // account for axisymmetric
                    Z = _z;     // account for axisymmetric
                    //
                    N1 = _n1;   // account for axisymmetric
                    N2 = _n2;   // account for axisymmetric
                    N3 = _n3;   // account for axisymmetric
                }
            }
        }


        // Constructors                                                                                                             
        public CentrifLoad(string name, string regionName, RegionTypeEnum regionType,
                           bool twoD, bool axisymmetric, bool complex, double phaseDeg)
            : this(name, regionName, regionType, new double[] { 0, 0, 0 }, new double[] { 0, 0, 0 }, 0,
                   twoD, axisymmetric, complex, phaseDeg)
        {
        }
        public CentrifLoad(string name, string regionName, RegionTypeEnum regionType, double[] point, double[] normal,
                           double rotationalSpeed, bool twoD, bool axisymmetric, bool complex, double phaseDeg)
            : base(name, twoD, complex, phaseDeg)
        {
            Axisymmetric = axisymmetric;    // account for axisymmetric
            //
            _regionName = regionName;
            RegionType = regionType;
            //
            X = new EquationContainer(typeof(StringLengthConverter), point[0]);
            Y = new EquationContainer(typeof(StringLengthConverter), point[1]);
            Z = new EquationContainer(typeof(StringLengthConverter), point[2]);
            //
            N1 = new EquationContainer(typeof(StringLengthConverter), normal[0]);
            N2 = new EquationContainer(typeof(StringLengthConverter), normal[1]);
            N3 = new EquationContainer(typeof(StringLengthConverter), normal[2]);
            //
            RotationalSpeed = new EquationContainer(typeof(StringRotationalSpeedConverter), rotationalSpeed);
        }


        // Methods                                                                                                                  
        [OnDeserialized]
        private void RestoreEquationCallbacks(StreamingContext context)
        {
            SetX(_x, false);
            SetY(_y, false);
            SetZ(_z, false);
            SetN1(_n1, false);
            SetN2(_n2, false);
            SetN3(_n3, false);
            SetRotationalSpeed(_rotationalSpeed, false);
        }
        private void SetX(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _x, value, CheckZero, checkEquation);
        }
        private void SetY(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _y, value, CheckZero, checkEquation);
        }
        private void SetZ(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _z, value, CheckZero, checkEquation);
        }
        private void SetN1(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _n1, value, CheckZero, checkEquation);
        }
        private void SetN2(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _n2, value, CheckOne, checkEquation);
        }
        private void SetN3(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _n3, value, CheckZero, checkEquation);
        }
        private void SetRotationalSpeed(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _rotationalSpeed, value, CheckNonNegative, checkEquation);
        }
        //
        private double CheckZero(double value) 
        {
            if (_axisymmetric) return 0;
            else return value;
        }
        private double CheckOne(double value)
        {
            if (_axisymmetric) return 1;
            else return value;
        }
        private double CheckNonNegative(double value)
        {
            if (value < 0) throw new CaeException("The value of the rotational speed must be non-negative.");
            else return value;
        }
        // IContainsEquations
        public override void CheckEquations()
        {
            base.CheckEquations();
            //
            _x.CheckEquation();
            _y.CheckEquation();
            _z.CheckEquation();
            _n1.CheckEquation();
            _n2.CheckEquation();
            _n3.CheckEquation();
            _rotationalSpeed.CheckEquation();
        }
    }
}
