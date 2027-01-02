// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeGlobals;
using CaeModel;

namespace FileInOut.Input
{
    internal class InpTemperatureData : InpConditionData
    {
        // Properties                                                                                                               
        public InpNodeRegion Region { get; set; }
        public double Temperature { get; set; }
        public string FileName { get; set; }
        public int StepNumber { get; set; }
        public string Signature { get { return Temperature.ToString(); } }


        // Methods                                                                                                                  
        public DefinedTemperature Create()
        {
            DefinedTemperature definedTemperature;
            if (FileName != null)
            {
                definedTemperature = new DefinedTemperature(Name, "", RegionTypeEnum.Selection, 0);
                definedTemperature.Type = DefinedTemperatureTypeEnum.FromFile;
                definedTemperature.FileName = FileName;
                definedTemperature.StepNumber = StepNumber;
            }
            else definedTemperature = new DefinedTemperature(Name, Region.Name, Region.Type, Temperature);
            if (AmplitudeName != null) definedTemperature.AmplitudeName = AmplitudeName;
            return definedTemperature;
        }
    }
}
