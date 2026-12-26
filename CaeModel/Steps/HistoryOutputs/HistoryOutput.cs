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
using System.ComponentModel;
using CaeGlobals;
using DynamicTypeDescriptor;

namespace CaeModel
{
    [PmxType(3247)]
    public enum TotalsTypeEnum
    {
        [StandardValue("Yes", Description = "Sum of external forces is printed in addition to the individual node values.")]
        Yes,
        [StandardValue("Only", Description = "Only sum of external forces is printed.")]
        Only,
        [StandardValue("No", Description = "Only individual node values are printed (default).")]
        No
    }

    [PmxType(3248)]
    public abstract partial class HistoryOutput : NamedClass, IMultiRegion
    {
        // Variables                                                                                                                
        [PmxKey(0)] private RegionTypeEnum _regionType;
        [PmxKey(1)] private string _regionName;
        [PmxKey(2)] private TotalsTypeEnum _totals;
        [PmxKey(3)] private int[] _creationIds;
        [PmxKey(4)] private Selection _creationData;
        [PmxKey(5)] private bool _global;


        // Properties                                                                                                               
        public string RegionName { get { return _regionName; } set { _regionName = value; } }
        public RegionTypeEnum RegionType { get { return _regionType; } set { _regionType = value; } }
        public TotalsTypeEnum TotalsType { get { return _totals; } set { _totals = value; } }
        public int[] CreationIds { get { return _creationIds; } set { _creationIds = value; } }
        public Selection CreationData { get { return _creationData; } set { _creationData = value; } }
        public bool Global { get { return _global; } set { _global = value; } }


        // Constructors                                                                                                             
        public HistoryOutput(string name, string regionName, RegionTypeEnum regionType)
            : base(name)
        {
            _regionName = regionName;
            _regionType = regionType;
            _totals = TotalsTypeEnum.No;
            _creationIds = null;
            _creationData = null;
            _global = true;
        }


    }
}
