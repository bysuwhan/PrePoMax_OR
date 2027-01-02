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
using System.ComponentModel;
using CaeGlobals;
using System.IO;
using DynamicTypeDescriptor;
using System.Drawing;
using System.Runtime.Serialization;
using vtkControl;

namespace PrePoMax
{
    [PmxType(10530)]
    public enum BackgroundType
    {
        [StandardValue("White", Description = "White color background.")]
        White,

        [StandardValue("Solid", Description = "One color background.")]
        Solid,

        [StandardValue("Gradient", DisplayName = "Gradient", Description = "Two color background.")]
        Gradient,

        [StandardValue("Radial", DisplayName = "Radial", Description = "Two color background from the center to the corners.")]
        Radial,
    }

    [PmxType(10531)]
    public class GraphicsSettings : ISettings
    {
        // Variables                                                                                                                
        [PmxKey(0)] private BackgroundType _backgroundType;
        [PmxKey(1)] private Color _topColor;
        [PmxKey(2)] private Color _bottomColor;
        [PmxKey(6)] private double _ambientComponent;
        [PmxKey(7)] private double _diffuseComponent;
        [PmxKey(14)] private bool _ambientOcclusion;
        [PmxKey(15)] private double _ambientOcclusionRadius;
        [PmxKey(16)] private int _ambientOcclusionKernelSize;
        [PmxKey(19)] private bool _antiAliasing;


        // Properties                                                                                                               
        public BackgroundType BackgroundType
        {
            get
            {
                return _backgroundType;
            }
            set
            {
                SetBackgroundType(value, false);
            }
        }
        public vtkBackgroundGradient BackgroundGradient
        {
            get
            {
                if (_backgroundType == BackgroundType.Gradient) return vtkBackgroundGradient.Vertical;
                else if (_backgroundType == BackgroundType.Radial) return vtkBackgroundGradient.Radial;
                else return vtkBackgroundGradient.None;
            }
        }
        public Color TopColor { get { return _topColor; } set { _topColor = value; } }
        public Color BottomColor { get { return _bottomColor; } set { _bottomColor = value; } }
        public double AmbientComponent
        {
            get { return _ambientComponent; }
            set
            {
                _ambientComponent = value;
                if (_ambientComponent < 0) _ambientComponent = 0;
                else if (_ambientComponent > 1) _ambientComponent = 1;
            }
        }
        public double DiffuseComponent
        {
            get { return _diffuseComponent; }
            set
            {
                _diffuseComponent = value;
                if (_diffuseComponent < 0) _diffuseComponent = 0;
                else if (_diffuseComponent > 1) _diffuseComponent = 1;
            }
        }
        public bool AntiAliasing { get { return _antiAliasing; } set { _antiAliasing = value; } }
        public bool AmbientOcclusion { get { return _ambientOcclusion; } set { _ambientOcclusion = value; } }
        public double AmbientOcclusionRadius
        {
            get { return _ambientOcclusionRadius; }
            set
            {
                _ambientOcclusionRadius = value;
                if (_ambientOcclusionRadius < 0.001) _ambientOcclusionRadius = 0.001;
                else if (_ambientOcclusionRadius > 1) _ambientOcclusionRadius = 1;
            }
        }
        public int AmbientOcclusionKernelSize
        {
            get { return _ambientOcclusionKernelSize; }
            set
            {
                _ambientOcclusionKernelSize = value;
                if (_ambientOcclusionKernelSize < 8) _ambientOcclusionKernelSize = 8;
                else if (_ambientOcclusionKernelSize > 512) _ambientOcclusionKernelSize = 512;
            }
        }


        // Constructors                                                                                                             
        public GraphicsSettings()
        {
            Reset();
        }


        // Methods                                                                                                                  
        public void CheckValues()
        {
        }
        internal void SetBackgroundType(BackgroundType backgroundType, bool darkMode)
        {
            if (backgroundType == _backgroundType) return;
            //
            _backgroundType = backgroundType;
            ResetBackgroundColors(darkMode);
        }
        internal void ResetBackground(bool darkMode)
        {
            _backgroundType = BackgroundType.Gradient;
            ResetBackgroundColors(darkMode);
        }
        private void ResetBackgroundColors(bool darkMode)
        {
            if (_backgroundType == BackgroundType.White) _bottomColor = Color.White;
            else if (_backgroundType == BackgroundType.Solid)
            {
                _bottomColor = darkMode ? Color.FromArgb(56, 56, 56) : Color.WhiteSmoke;
            }
            else
            {
                _topColor = darkMode ? Color.FromArgb(39, 39, 39) : Color.Gainsboro;
                _bottomColor = darkMode ? Color.FromArgb(72, 72, 72) : Color.WhiteSmoke;
            }
        }
        public void Reset()
        {
            ResetBackground(false);
            _ambientComponent = 0.6;
            _diffuseComponent = 0.6;
            _ambientOcclusion = false;
            _ambientOcclusionRadius = 0.05;
            _ambientOcclusionKernelSize = 64;
            _antiAliasing = true;
        }
    }
}
