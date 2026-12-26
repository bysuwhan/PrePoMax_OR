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
using System.Drawing;

namespace CaeModel
{
    [PmxType(3203)]
    public abstract partial class Section : NamedClass, IMultiRegion, IContainsEquations
    {
        // Variables                                                                                                                
        [PmxKey(0)] private string _materialName;
        [PmxKey(1)] private string _regionName;
        [PmxKey(2)] private RegionTypeEnum _regionType;
        [PmxKey(3)] private int[] _creationIds;
        [PmxKey(4)] private Selection _creationData;
        [PmxKey(5)] private EquationContainer _thickness;
        [PmxKey(6)] private bool _twoD;


        // Properties                                                                                                               
        public string MaterialName { get { return _materialName; } set { _materialName = value; } }
        public string RegionName { get { return _regionName; } set { _regionName = value; } }
        public RegionTypeEnum RegionType { get { return _regionType; } set { _regionType = value; } }
        public int[] CreationIds { get { return _creationIds; } set { _creationIds = value; } }
        public Selection CreationData { get { return _creationData; } set { _creationData = value; } }
        public EquationContainer Thickness { get { return _thickness; } set { SetThickness(value); } }
        public bool TwoD { get { return _twoD; } }


        // Constructors                                                                                                             
        public Section(string name, string materialName, string regionName, RegionTypeEnum regionType, double thickness, bool twoD) 
            : base(name)
        {
            _materialName = materialName;
            _regionName = regionName;
            _regionType = regionType;
            _creationIds = null;
            _creationData = null;
            Thickness = new EquationContainer(typeof(StringLengthConverter), thickness);
            _twoD = twoD;
        }


        // Methods                                                                                                                  
        [OnDeserialized]
        private void RestoreEquationCallbacks(StreamingContext context)
        {
            SetThickness(_thickness, false);
        }
        private void SetThickness(EquationContainer value, bool checkEquation = true)
        {
            EquationContainer.SetAndCheck(ref _thickness, value, CheckPositive, checkEquation);
        }
        //
        private double CheckPositive(double value)
        {
            if (value <= 0) throw new Exception("Value of the section thickness must be larger than zero.");
            else return value;
        }
        // IContainsEquations
        public virtual void CheckEquations()
        {
            _thickness.CheckEquation();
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
