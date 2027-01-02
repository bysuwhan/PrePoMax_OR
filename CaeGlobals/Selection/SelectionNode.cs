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
using System.Runtime.Serialization;

namespace CaeGlobals
{
    [PmxType(1026)]
    public abstract partial class SelectionNode
    {
        // Variables                                                                                                                
        [PmxKey(0)] protected vtkSelectOperation _selectOperation;
        [PmxKey(1)] protected int[] _partIds;
        [NonSerialized] protected int _hash;


        // Properties                                                                                                               
        public vtkSelectOperation SelectOperation { get { return _selectOperation; } }
        public int[] PartIds { get { return _partIds; } }
        public int Hash { get { return _hash; } set { _hash = value; } }


        // Constructors                                                                                                             
        public SelectionNode(vtkSelectOperation selectOperation)
            : this(selectOperation, null)
        {
        }
        public SelectionNode(vtkSelectOperation selectOperation, int[] partIds)
        {
            _selectOperation = selectOperation;
            _partIds = partIds;
            _hash = -1;
        }


        // Methods                                                                                                                  
        [OnDeserializing]
        private void ResetHash(StreamingContext context)
        {
            _hash = -1;
        }
        public void SetSelectOperation(vtkSelectOperation selectOperation)
        {
            _selectOperation = selectOperation;
        }
    }
}
