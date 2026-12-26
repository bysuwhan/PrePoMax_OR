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
using CaeGlobals;
using DynamicTypeDescriptor;

namespace CaeMesh
{
    [PmxType(2147)]
    public partial class FeMeshRefinement : MeshSetupItem
    {
        // Variables                                                                                                                
        [PmxKey(0)] private double _meshSize;


        // Properties                                                                                                               
        public double MeshSize 
        {
            get { return _meshSize; } 
            set
            {
                _meshSize = value;
                if (_meshSize < 1E-10) _meshSize = 1E-10;
            } 
        }


        // Constructors                                                                                                             
        public FeMeshRefinement(string name)
            : base(name)
        {
            Reset();
        }
        public FeMeshRefinement(FeMeshRefinement meshRefinement)
            : base("tmpName")
        {
            CopyFrom(meshRefinement);
        }


        // Methods                                                                                                                  
        public override void Reset()
        {
            base.Reset();
            //
            _meshSize = 1;
        }
        public void CopyFrom(FeMeshRefinement meshRefinement)
        {
            base.CopyFrom(meshRefinement);
            //
            _meshSize = meshRefinement.MeshSize;
        }
        public FeMeshRefinement DeepCopy()
        {
            return new FeMeshRefinement(this);
        }
    }
}
