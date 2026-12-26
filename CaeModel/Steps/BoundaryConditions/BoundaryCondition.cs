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
using System.Drawing;
using System.Runtime.Serialization;

namespace CaeModel
{
    [PmxType(3207)]
    public partial class BoundaryCondition : NamedClass, IMultiRegion, IContainsEquations
    {
        // Variables                                                                                                                
        [PmxKey(0)] private string _regionName;
        [PmxKey(1)] private RegionTypeEnum _regionType;
        [PmxKey(2)] private int[] _creationIds;
        [PmxKey(3)] private Selection _creationData;
        [PmxKey(4)] protected bool _twoD;
        [PmxKey(5)] protected string _amplitudeName;
        [PmxKey(6)] protected string _coordinateSystemName;
        [PmxKey(7)] protected bool _complex;
        [PmxKey(8)] protected EquationContainer _phaseDeg;
        [PmxKey(9)] protected Color _color;


        // Properties                                                                                                               
        public static Color DefaultColor { get { return Color.LimeGreen; } }
        public string RegionName { get { return _regionName; } set { _regionName = value; } }
        public RegionTypeEnum RegionType { get { return _regionType; } set { _regionType = value; } }
        public int[] CreationIds { get { return _creationIds; } set { _creationIds = value; } }
        public Selection CreationData { get { return _creationData; } set { _creationData = value; } }
        public bool TwoD { get { return _twoD; } }
        public string AmplitudeName
        {
            get
            {
                if (_amplitudeName == null) return Amplitude.DefaultAmplitudeName;
                else return _amplitudeName;
            }
            set
            {
                _amplitudeName = value;
                if (_amplitudeName == Amplitude.DefaultAmplitudeName) _amplitudeName = null;
            }
        }
        public string CoordinateSystemName
        {
            get
            {
                if (_coordinateSystemName == null) return CoordinateSystem.DefaultCoordinateSystemName;
                else return _coordinateSystemName;
            }
            set
            {
                _coordinateSystemName = value;
                if (_coordinateSystemName == CoordinateSystem.DefaultCoordinateSystemName) _coordinateSystemName = null;
            }
        }
        public bool Complex { get { return _complex; } set { _complex = value; } }
        public EquationContainer PhaseDeg { get { return _phaseDeg; } set { SetPhaseDeg(value); } }
        public Color Color
        {
            get
            {
                // Compatibility for version v0.6.0
                if (_color == Color.Empty) _color = DefaultColor;
                //
                return _color;
            }
            set { _color = value; }
        }


        // Constructors                                                                                                             
        public BoundaryCondition(string name, string regionName, RegionTypeEnum regionType, bool twoD,
                                 bool complex, double phaseDeg, bool constant = false)
            : base(name) 
        {
            _regionName = regionName;
            _regionType = regionType;
            _creationIds = null;
            _creationData = null;
            _twoD = twoD;
            _amplitudeName = null;
            _coordinateSystemName = null;
            _complex = complex;
            PhaseDeg = new EquationContainer(typeof(StringAngleDegConverter), phaseDeg, null, constant);
            _color = DefaultColor;
        }


        // Methods                                                                                                                  
        [OnDeserialized]
        private void RestoreEquationCallbacks(StreamingContext context)
        {
            SetPhaseDeg(_phaseDeg, false);
        }
        private void SetPhaseDeg(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _phaseDeg, value, CheckAngle, checkEquation);
        }
        //
        public Vec3D GetDirectionX(CoordinateSystem coordinateSystem, double[] coor = null)
        {
            Vec3D direction = new Vec3D(1, 0, 0);
            if (coordinateSystem != null) direction = coordinateSystem.DirectionX(coor);
            return direction;
        }
        public Vec3D GetDirectionY(CoordinateSystem coordinateSystem, double[] coor = null)
        {
            Vec3D direction = new Vec3D(0, 1, 0);
            if (coordinateSystem != null) direction = coordinateSystem.DirectionY(coor);
            return direction;
        }
        public Vec3D GetDirectionZ(CoordinateSystem coordinateSystem, double[] coor = null)
        {
            Vec3D direction = new Vec3D(0, 0, 1);
            if (coordinateSystem != null) direction = coordinateSystem.DirectionZ(coor);
            return direction;
        }
        private double CheckAngle(double value)
        {
            return Tools.GetPhase360(value);
        }
        // IContainsEquations
        public virtual void CheckEquations()
        {
            _phaseDeg.CheckEquation();
        }
        public virtual bool TryCheckEquations()
        {
            try
            {
                CheckEquations();
                return true;
            }
            catch (Exception ex) { return false; }
        }
    }
}
