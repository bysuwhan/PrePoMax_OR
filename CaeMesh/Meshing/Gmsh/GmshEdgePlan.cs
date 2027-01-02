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
using GmshCommon;

namespace CaeMesh
{
    /// <summary>
    /// The nodes planned on a straight edge of a sweep source, as shares of its length from its first vertex on, and those of
    /// them the cuts of the source end at.
    /// </summary>
    internal sealed class GmshEdgePlan
    {
        // Variables                                                                                                               
        private readonly int _edgeId;
        private readonly double[] _shares;
        private readonly (int Index, double Share)[] _stations;


        // Properties                                                                                                              
        public int EdgeId { get { return _edgeId; } }
        public double[] Shares { get { return _shares; } }
        /// <summary>
        /// The ends of the cuts, each with the number of elements before it.
        /// </summary>
        public (int Index, double Share)[] Stations { get { return _stations; } }


        // Constructors                                                                                                            
        public GmshEdgePlan(int edgeId, double[] shares, (int Index, double Share)[] stations)
        {
            _edgeId = edgeId;
            _shares = shares;
            _stations = stations;
        }


        // Methods                                                                                                                 
        /// <summary>
        /// The plan seen from the last vertex of the edge.
        /// </summary>
        public GmshEdgePlan Turn()
        {
            return new GmshEdgePlan(_edgeId, Turn(_shares), _stations.Reverse().Select(station =>
                (_shares.Length + 1 - station.Index, 1 - station.Share)).ToArray());
        }
        public static double[] Turn(double[] shares)
        {
            return shares.Reverse().Select(share => 1 - share).ToArray();
        }
        /// <summary>
        /// The nodes edges across from each other can share: the mean of their plans, moved between the ends of the cuts so
        /// that every cut still ends where it is planned. Null when the plans have other numbers of elements, or put so
        /// different numbers of them between the cuts that the elements there would be out of proportion.
        /// </summary>
        public static double[] Join(GmshEdgePlan[] plans, double maxSizeRatio)
        {
            int count = plans[0]._shares.Length + 1;
            if (plans.Any(plan => plan._shares.Length + 1 != count)) return null;
            double[] mean = Enumerable.Range(0, count + 1).Select(k => plans.Average(plan => plan.GetShare(k))).ToArray();
            var stations = plans.SelectMany(plan => plan._stations).GroupBy(station => station.Index)
                                .Select(group => (Index: group.Key, Share: group.Average(station => station.Share)))
                                .Concat(new[] { (Index: 0, Share: 0.0), (Index: count, Share: 1.0) })
                                .OrderBy(station => station.Index).ToArray();
            double[] joined = new double[count - 1];
            for (int s = 1; s < stations.Length; s++)
            {
                var from = stations[s - 1];
                var to = stations[s];
                double ratio = (to.Share - from.Share) / (mean[to.Index] - mean[from.Index]);
                if (ratio < 1 / maxSizeRatio || ratio > maxSizeRatio) return null;
                for (int k = from.Index + 1; k <= Math.Min(to.Index, count - 1); k++)
                    joined[k - 1] = from.Share + ratio * (mean[k] - mean[from.Index]);
            }
            return joined;
        }
        /// <summary>
        /// The share of the edge the given number of elements ends at.
        /// </summary>
        public double GetShare(int index)
        {
            return index == 0 ? 0 : index > _shares.Length ? 1 : _shares[index - 1];
        }
    }
}
