// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;

namespace PrePoMax
{
    /// <summary>
    /// What a picked point lies on: a vertex, an edge or a surface with its normal, or the node closest to it.
    /// </summary>
    public class PickedPlace
    {
        private const double _minNormalCosine = 0.7;


        // Properties                                                                                                               
        public double[] Point { get; private set; }
        public string KindName { get; private set; }
        public double[] Normal { get; private set; }
        // The distance of a click beside an edge, and what another mesh of the same edge can change it by
        public double EdgeDistance { get; set; }
        public double EdgeTolerance { get; set; }
        public double[] NodePoint { get; set; }


        // Constructors                                                                                                             
        public PickedPlace(double[] point, string kindName, double[] normal)
        {
            Point = point;
            KindName = kindName;
            Normal = normal;
        }


        // Methods                                                                                                                  
        public bool HasSamePoint(PickedPlace place)
        {
            return Point[0] == place.Point[0] && Point[1] == place.Point[1] && Point[2] == place.Point[2];
        }
        public double GetNodeShift(PickedPlace place)
        {
            if (NodePoint == null || place.NodePoint == null) return 0;
            return Math.Sqrt(Math.Pow(NodePoint[0] - place.NodePoint[0], 2) + Math.Pow(NodePoint[1] - place.NodePoint[1], 2) +
                             Math.Pow(NodePoint[2] - place.NodePoint[2], 2));
        }
        public bool FacesAnotherWay(PickedPlace place)
        {
            if (KindName != "surface" || place.KindName != "surface" || Normal == null || place.Normal == null) return false;
            //
            return Math.Abs(Normal[0] * place.Normal[0] + Normal[1] * place.Normal[1] +
                            Normal[2] * place.Normal[2]) < _minNormalCosine;
        }
    }
}
