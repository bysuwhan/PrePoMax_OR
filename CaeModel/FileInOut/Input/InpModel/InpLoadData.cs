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
using CaeGlobals;
using CaeModel;

namespace FileInOut.Input
{
    internal class InpLoadData : InpConditionData
    {
        // Variables                                                                                                                
        private readonly string _keyword;
        private readonly Type _type;


        // Properties                                                                                                               
        public string Keyword { get { return _keyword; } }
        public Type Type { get { return _type; } }
        public string RegionName { get; set; }
        public RegionTypeEnum RegionType { get; set; }
        public InpNodeRegion NodeRegion { get; set; }
        // Node ids, element ids, or 10 * element id + the number of the face name
        public int[] Ids { get; set; }
        public double[] Values { get; set; }
        // The components given in the deck, for the loads that are given by components
        public bool[] IsGiven { get; set; }
        public double[] Axis { get; set; }
        public HashSet<int> Faces { get; set; }
        public string FaceKind { get; set; }
        public bool IsFaceLoad { get { return FaceKind != null; } }
        public bool IsSingleElement { get; set; }
        public bool AddFlux { get; set; }
        public bool IsCavity { get; set; }
        public string CavityName { get; set; }
        public string SecondAmplitudeName { get; set; }
        public double PhaseDeg { get; set; }
        public string Signature
        {
            get { return _type.Name + "|" + string.Join("|", Values) + "|" + (IsGiven == null ? "" : string.Join("|", IsGiven)); }
        }


        // Constructors                                                                                                             
        public InpLoadData(string keyword, Type type, int numOfValues)
        {
            _keyword = keyword;
            _type = type;
            Values = new double[numOfValues];
            Reached = new double[numOfValues];
        }


        // Methods                                                                                                                  
        public InpLoadData GetClone()
        {
            InpLoadData clone = (InpLoadData)MemberwiseClone();
            clone.Values = Values.ToArray();
            clone.Reached = Reached.ToArray();
            if (IsGiven != null) clone.IsGiven = IsGiven.ToArray();
            return clone;
        }
        public InpLoadData GetWithout(bool[] components)
        {
            if (IsGiven == null) return null;
            //
            InpLoadData clone = GetClone();
            for (int i = 0; i < components.Length; i++)
            {
                if (!components[i]) continue;
                clone.IsGiven[i] = false;
                clone.Values[i] = 0;
                clone.Reached[i] = 0;
            }
            return clone.IsGiven.Any(given => given) ? clone : null;
        }
        public void AddReached(InpLoadData previous, bool isSameRegion)
        {
            for (int i = 0; i < Reached.Length; i++)
            {
                if (IsGiven != null && (!IsGiven[i] || (previous.IsGiven != null && !previous.IsGiven[i]))) continue;
                Reached[i] += isSameRegion && previous.Type == _type ? previous.Reached[i] : double.NaN;
            }
        }
        public string GetFamily()
        {
            // The pressures and the edge loads act on the same faces
            return _type == typeof(ShellEdgeLoad) ? typeof(DLoad).Name : _type.Name;
        }
        public string GetBaseName()
        {
            if (_type == typeof(CLoad)) return "Concentrated_force";
            else if (_type == typeof(MomentLoad)) return "Moment";
            else if (_type == typeof(DLoad)) return "Pressure";
            else if (_type == typeof(ShellEdgeLoad)) return "Normal_shell_edge_load";
            else if (_type == typeof(GravityLoad)) return "Gravity";
            else if (_type == typeof(CentrifLoad)) return "Centrifugal_load";
            else if (_type == typeof(BodyForce)) return "Body_force";
            else if (_type == typeof(CFlux)) return "Concentrated_flux";
            else if (_type == typeof(DFlux)) return "Surface_flux";
            else if (_type == typeof(BodyFlux)) return "Body_flux";
            else if (_type == typeof(FilmHeatTransfer)) return "Convective_film";
            else return "Radiation";
        }
        public bool IsSameExceptValues(InpLoadData load)
        {
            if (_type != load.Type || RegionName != load.RegionName || RegionType != load.RegionType ||
                AmplitudeName != load.AmplitudeName) return false;
            if (_type == typeof(CentrifLoad)) return IsSameBodyLoad(load);
            if (_type == typeof(GravityLoad)) return AreParallel(Values, load.Values, true);
            return true;
        }
        public bool IsSameBodyLoad(InpLoadData load)
        {
            // The solver compares the set name and the direction
            if (_type != load.Type || RegionName != load.RegionName) return false;
            if (_type == typeof(GravityLoad)) return AreParallel(Values, load.Values, false);
            //
            if (!AreParallel(Axis.Skip(3).ToArray(), load.Axis.Skip(3).ToArray(), false)) return false;
            // A point moved in the direction of the axis gives an other load
            Vec3D offset = new Vec3D(Axis[0] - load.Axis[0], Axis[1] - load.Axis[1], Axis[2] - load.Axis[2]);
            return offset.Len < 1E-10 || AreParallel(offset.Coor, Axis.Skip(3).ToArray(), false);
        }
        private static bool AreParallel(double[] a, double[] b, bool alsoOpposite)
        {
            Vec3D first = new Vec3D(a[0], a[1], a[2]);
            Vec3D second = new Vec3D(b[0], b[1], b[2]);
            if (first.Len < 1E-10 || second.Len < 1E-10) return alsoOpposite;
            double cos = Vec3D.DotProduct(first, second) / (first.Len * second.Len);
            return Math.Abs((alsoOpposite ? Math.Abs(cos) : cos) - 1) < 1E-10;
        }
        public Load Create(bool twoD, bool axisymmetric, bool complex)
        {
            Load load;
            if (_type == typeof(CLoad))
                load = new CLoad(Name, RegionName, RegionType, Values[0], Values[1], Values[2], twoD, complex, PhaseDeg);
            else if (_type == typeof(MomentLoad))
                load = new MomentLoad(Name, RegionName, RegionType, Values[0], Values[1], Values[2], twoD, complex, PhaseDeg);
            else if (_type == typeof(DLoad))
                load = new DLoad(Name, RegionName, RegionType, Values[0], twoD, complex, PhaseDeg);
            else if (_type == typeof(ShellEdgeLoad))
                load = new ShellEdgeLoad(Name, RegionName, RegionType, Values[0], twoD, complex, PhaseDeg);
            else if (_type == typeof(GravityLoad))
                load = new GravityLoad(Name, RegionName, RegionType, Values[0], Values[1], Values[2], twoD, complex, PhaseDeg);
            else if (_type == typeof(CentrifLoad))
                load = new CentrifLoad(Name, RegionName, RegionType, Axis.Take(3).ToArray(), Axis.Skip(3).ToArray(),
                                       Math.Sqrt(Values[0]), twoD, axisymmetric, complex, PhaseDeg);
            else if (_type == typeof(BodyForce))
                load = new BodyForce(Name, RegionName, RegionType, Values[0], Values[1], Values[2], twoD, complex, PhaseDeg);
            else if (_type == typeof(CFlux))
            {
                CFlux flux = new CFlux(Name, RegionName, RegionType, Values[0], twoD);
                flux.AddFlux = AddFlux;
                load = flux;
            }
            else if (_type == typeof(DFlux)) load = new DFlux(Name, RegionName, RegionType, Values[0], twoD);
            else if (_type == typeof(BodyFlux)) load = new BodyFlux(Name, RegionName, RegionType, Values[0], twoD);
            else if (_type == typeof(FilmHeatTransfer))
            {
                FilmHeatTransfer film = new FilmHeatTransfer(Name, RegionName, RegionType, Values[0], Values[1], twoD);
                if (SecondAmplitudeName != null) film.CoefficientAmplitudeName = SecondAmplitudeName;
                load = film;
            }
            else
            {
                RadiationHeatTransfer radiation = new RadiationHeatTransfer(Name, RegionName, RegionType, Values[0], Values[1],
                                                                            twoD);
                radiation.CavityRadiation = IsCavity;
                if (CavityName != null) radiation.CavityName = CavityName;
                if (SecondAmplitudeName != null) radiation.EmissivityAmplitudeName = SecondAmplitudeName;
                load = radiation;
            }
            if (AmplitudeName != null) load.AmplitudeName = AmplitudeName;
            return load;
        }
    }
}
