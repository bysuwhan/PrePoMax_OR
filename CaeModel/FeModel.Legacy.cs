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
using CaeMesh;
using CaeGlobals;
using System.Runtime.Serialization;
using Calculix = FileInOut.Output.Calculix;

namespace CaeModel
{
    public partial class FeModel
    {
        // Constructor                                                                                                              
        public FeModel(SerializationInfo info, StreamingContext context)
        {
            StringComparer sc = StringComparer.OrdinalIgnoreCase;
            // Compatibility for version v.0.6.0
            _surfaceInteractions = new CaeGlobals.OrderedDictionary<string, SurfaceInteraction>("Surface Tractions", sc);
            _contactPairs = new CaeGlobals.OrderedDictionary<string, ContactPair>("Contact Pairs", sc);
            // Compatibility for version v.0.7.0
            _unitSystem = new UnitSystem();
            // Compatibility for version v.0.8.0
            _hashName = Tools.GetRandomString(8);
            // Compatibility for version v.1.0.0
            _initialConditions = new CaeGlobals.OrderedDictionary<string, InitialCondition>("Initial Conditions", sc);
            // Compatibility for version v.2.3.3
            _distributions = new CaeGlobals.OrderedDictionary<string, Distribution>("Distributions", sc);
            // Compatibility for version v.1.2.1
            _amplitudes = new CaeGlobals.OrderedDictionary<string, Amplitude>("Amplitudes", sc);
            // Compatibility for version v.1.4.0
            _parameters = new EquationParameterCollection();
            // Compatibility for version v.2.3.9
            _userViews = new CaeGlobals.OrderedDictionary<string, UserViewParameters>("User Views", sc);
            // Compatibility for models saved before CalculiX keyword overrides were introduced
            _calculixKeywordOverrides = new List<Calculix.CalculixKeywordOverride>();
            // Compatibility for models saved before material orientations were introduced
            _materialOrientations = new CaeGlobals.OrderedDictionary<string, MaterialOrientation>("Material Orientations", sc);
            //
            foreach (SerializationEntry entry in info)
            {
                switch (entry.Name)
                {
                    case "<Name>k__BackingField":               // Compatibility for version v.0.5.1
                    case "_name":
                        _name = (string)entry.Value; break;
                    case "_geometry":
                        _geometry = (FeMesh)entry.Value; break;
                    case "_mesh":
                        _mesh = (FeMesh)entry.Value; break;
                    case "_userViews":
                        _userViews = (CaeGlobals.OrderedDictionary<string, UserViewParameters>)entry.Value;
                        break;
                    case "_parameters":                         // Compatibility for version v.2.1.11
                        if (entry.Value is CaeGlobals.OrderedDictionary<string, EquationParameter> dic)
                        {
                            dic.OnDeserialization(null);
                            _parameters = new EquationParameterCollection(dic);
                        }
                        else _parameters = (EquationParameterCollection)entry.Value;
                        break;
                    case "_materials":
                        if (entry.Value is Dictionary<string, Material> md)
                        {
                            // Compatibility for version v.0.5.1
                            md.OnDeserialization(null);
                            _materials = new CaeGlobals.OrderedDictionary<string, Material>("Materials", md, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, Material> mod) _materials = mod;
                        else if (entry.Value == null) _materials = null;
                        else throw new NotSupportedException();
                        break;
                    case "_sections":
                        if (entry.Value is Dictionary<string, Section> sd)
                        {
                            // Compatibility for version v.0.5.1
                            sd.OnDeserialization(null);
                            _sections = new CaeGlobals.OrderedDictionary<string, Section>("Sections", sd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, Section> sod) _sections = sod;
                        else if (entry.Value == null) _sections = null;
                        else throw new NotSupportedException();
                        break;
                    case "_constraints":
                        if (entry.Value is Dictionary<string, Constraint> cd)   
                        {
                            // Compatibility for version v.0.5.1
                            cd.OnDeserialization(null);
                            _constraints = new CaeGlobals.OrderedDictionary<string, Constraint>("Constraints", cd, sc);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<string, Constraint> cod) _constraints = cod;
                        else if (entry.Value == null) _constraints = null;
                        else throw new NotSupportedException();
                        break;
                    case "_surfaceInteractions":
                        _surfaceInteractions = (CaeGlobals.OrderedDictionary<string, SurfaceInteraction>)entry.Value; break;
                    case "_contactPairs":
                        _contactPairs = (CaeGlobals.OrderedDictionary<string, ContactPair>)entry.Value; break;
                    case "_distributions":
                        _distributions = (CaeGlobals.OrderedDictionary<string, Distribution>)entry.Value; break;
                    case "_materialOrientations":
                        _materialOrientations = (CaeGlobals.OrderedDictionary<string, MaterialOrientation>)entry.Value; break;
                    case "_amplitudes":
                        _amplitudes = (CaeGlobals.OrderedDictionary<string, Amplitude>)entry.Value; break;
                    case "_initialConditions":
                        _initialConditions = (CaeGlobals.OrderedDictionary<string, InitialCondition>)entry.Value; break;
                    case "_stepCollection":
                        _stepCollection = (StepCollection)entry.Value; break;
                    case "_calculixUserKeywords":
                        if (entry.Value is Dictionary<int[], Calculix.CalculixUserKeyword> cukd)
                        {
                            // Compatibility for version v.0.5.1
                            cukd.OnDeserialization(null);
                            _calculixUserKeywords = new CaeGlobals.OrderedDictionary<int[], Calculix.CalculixUserKeyword>("Keywords", cukd);
                        }
                        else if (entry.Value is CaeGlobals.OrderedDictionary<int[], Calculix.CalculixUserKeyword> cukod)
                            _calculixUserKeywords = cukod;
                        else if (entry.Value == null) _calculixUserKeywords = null;
                        else throw new NotSupportedException();
                        break;
                    case "_calculixKeywordOverrides":
                        CalculixKeywordOverrides = (List<Calculix.CalculixKeywordOverride>)entry.Value;
                        break;
                    case "_properties":
                        _properties = (ModelProperties)entry.Value;
                        break;
                    case "_unitSystem":
                        _unitSystem = (UnitSystem)entry.Value; break;
                    case "_hashName":
                        _hashName = (string)entry.Value; break;
                    default:
                        throw new NotSupportedException();
                }
            }
            //
            _unitSystem.SetConverterUnits();
            //
            // Call it to load the dictionary immediately
            //_parameters.OnDeserialization(null);    
            //_geometry.Parts.OnDeserialization(null);
            //_mesh.Parts.OnDeserialization(null);
            //UpdateNCalcParameters();  // is called after the data is read from binary reader
        }
    }
}
