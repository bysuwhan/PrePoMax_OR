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
using CaeModel;
using CaeMesh;
using CaeGlobals;

namespace FileInOut.Output.Calculix
{
    [PmxType(3161)]
    internal class CalImportedSTLoad : CalLoad
    {
        // Variables                                                                                                                
        [PmxKey(0)] private ImportedSTLoad _load;
        [PmxKey(1)] private CLoad[] _cLoads;
        [PmxKey(2)] private ComplexLoadTypeEnum _complexLoadType;
        [NonSerialized] private FeMesh _mesh;


        // Properties                                                                                                               


        // Constructor                                                                                                              
        public CalImportedSTLoad(FeModel model, ImportedSTLoad load, ComplexLoadTypeEnum complexLoadType)
        {
            _mesh = model.Mesh;
            _load = load;
            _load.ImportLoad();
            _cLoads = model.GetNodalCLoadsFromImportedSurfaceTraction(_load);
            _complexLoadType = complexLoadType;
        }


        // Methods                                                                                                                  
        public override string GetKeywordString()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("** Name: " + _load.Name);
            string amplitude = "";
            if (_load.AmplitudeName != Amplitude.DefaultAmplitudeName) amplitude = ", Amplitude=" + _load.AmplitudeName;
            //
            string loadCase = GetComplexLoadCase(_complexLoadType);
            //
            sb.AppendFormat("*Cload{0}{1}{2}{3}", amplitude, loadCase, OpTypeString(), Environment.NewLine);
            //
            return sb.ToString();
        }
        public override string GetDataString()
        {
            StringBuilder sb = new StringBuilder();
            //
            double ratio = GetComplexRatio(_complexLoadType, _load.PhaseDeg.Value);
            //
            if (_cLoads != null)
            {
                foreach (var cLoad in _cLoads)
                {
                    double[] force = new double[] { cLoad.F1.Value, cLoad.F2.Value, cLoad.F3.Value };
                    force = GetVectorInNodeDirections(cLoad.NodeId, force, _mesh);
                    //
                    for (int dir = 1; dir <= force.Length; dir++)
                    {
                        if (force[dir - 1] == 0) continue;
                        sb.AppendFormat("{0}, {1}, {2}", cLoad.NodeId, dir, (ratio * force[dir - 1]).ToCalculiX16String());
                        sb.AppendLine();
                    }
                }
            }
            return sb.ToString();
        }
    }
}
