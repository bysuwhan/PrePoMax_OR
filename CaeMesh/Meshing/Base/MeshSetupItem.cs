// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using Octree;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CaeMesh
{
    [PmxType(2093)]
    public abstract partial class MeshSetupItem : NamedClass, IContainsPropertyEquations
    {
        // Variables                                                                                                                
        [PmxKey(0)] protected int[] _creationIds;
        [PmxKey(2)] protected PropertyEquations _propertyEquations;
        [PmxKey(1)] protected Selection _creationData;
        [PmxKey(3)] protected MissingReference[] _missingReferences;


        // Properties                                                                                                               
        public int[] CreationIds { get { return _creationIds; } set { _creationIds = value; } }
        public Selection CreationData { get { return _creationData; } set { _creationData = value; } }
        public MissingReference[] MissingReferences
        {
            get { return _missingReferences ?? new MissingReference[0]; }
            set { _missingReferences = value == null || value.Length == 0 ? null : value; }
        }
        public bool HasMissingReferences { get { return _missingReferences != null; } }
        public virtual MesherTypeEnum MesherType { get { return MesherTypeEnum.None; } }
        public PropertyEquations PropertyEquations
        {
            get
            {
                // Compatibility for version v3.0.0
                if (_propertyEquations == null) _propertyEquations = new PropertyEquations();
                return _propertyEquations;
            }
        }


        // Constructors                                                                                                             
        public MeshSetupItem(string name)
            : base(name)
        {
            _creationIds = null;
            _creationData = null;
        }
        public MeshSetupItem(MeshSetupItem meshSetupItem)
            : base("tmpName")
        {
            CopyFrom(meshSetupItem);
        }


        // Methods                                                                                                                  
        public virtual void Reset()
        {
            // Do not clear the selection
            //_creationIds = null;
            //_creationData = null;
        }
        public void CopyFrom(MeshSetupItem meshSetupItem)
        {
            base.CopyFrom(meshSetupItem);
            //
            _creationIds = meshSetupItem.CreationIds?.ToArray();
            _creationData = meshSetupItem.CreationData?.DeepCopy(true, false);
            _propertyEquations = meshSetupItem.PropertyEquations.DeepClone();
            MissingReferences = meshSetupItem.MissingReferences.ToArray();
        }

    }
}
