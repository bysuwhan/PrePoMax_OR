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
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using CaeGlobals;

namespace UserControls
{
    public partial class FrmDiagramView : Form
    {
        // Variables                                                                                                                
        private double[] _x;
        private double[][] _y;
        private double[] _xAvg;
        private double[][] _yAvg;
        private Color[] colors = new Color[] { Color.Red, Color.Green, Color.Blue, Color.Orange, Color.Violet, Color.Black };
        private int _initialHeight;


        // Properties                                                                                                               
        public string XAxisTitle { get; set; }
        public string YAxisTitle { get; set; }
        public string[] CurveNames { get; set; }
        public bool StartPlotAtZero { get; set; }


        // Constructor                                                                                                              
        public FrmDiagramView()
        {
            InitializeComponent();
            UserControls.DarkTheme.Apply(this);
            UserControls.FormDpiScaler.Attach(this);
            plotView.SetFont("Arial", 14);
            plotView.PlotLegend.ShowBorder = true;
            //
            XAxisTitle = "X axis";
            YAxisTitle = "Data";
            StartPlotAtZero = false;
        }


        // Overrides                                                                                                                
        protected override void SetVisibleCore(bool value)
        {
            bool cloaked = CaeGlobals.PaintedShow.Begin(this, value);
            try
            {
                base.SetVisibleCore(value);
            }
            finally
            {
                CaeGlobals.PaintedShow.End(this, cloaked);
            }
        }


        // Event handlers                                                                                                           
        private void DiagramView_Load(object sender, EventArgs e)
        {
            _initialHeight = Height;
            UpdateData();
        }
        private void btnClose_Click(object sender, EventArgs e)
        {
            Hide();
        }
        private void DiagramView_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }
        private void FrmDiagramView_VisibleChanged(object sender, EventArgs e)
        {
            if (this.Visible) ResetSizeAndLocation();
        }


        // Methods                                                                                                                  
        public void ResetSizeAndLocation()
        {
            if (Owner != null)
            {
                Height = Math.Max(Owner.Height, _initialHeight);
                Width = (int)(Height * 4.0 / 3.0);
                //
                var myScreen = Screen.FromControl(Owner);
                int screenWidth = myScreen.Bounds.Width;
                int center = Owner.Left + Owner.Width / 2;
                if (center < screenWidth / 2)
                {
                    Point location = Owner.Location.DeepClone();
                    location.X += (Owner.Width - 15 + 3);
                    Location = location;
                }
                else
                {
                    Point location = Owner.Location.DeepClone();
                    location.X -= (Width - 15 + 3);
                    Location = location;
                }
            }
        }
        public void SetData(double[] xData, double[][] yData)
        {
            _x = xData;
            _y = yData;
            //
            UpdateData();
        }
        public void GetData(out double[] xData, out double[][] yData)
        {
            UpdateData();
            //
            xData = _xAvg.ToArray();
            yData = _yAvg.ToArray();
        }
        private void UpdateData()
        {
            try
            {
                if (_x == null) return;
                //
                ApplyFilter();
                PlotData();
            }
            catch { }
        }
        private void ApplyFilter()
        {
            // Make a copy
            _xAvg = _x.ToArray();
            _yAvg = new double[_y.Length][];
            for (int i = 0; i < _y.Length; i++) _yAvg[i] = _y[i].ToArray();
        }
        private void PlotData()
        {
            plotView.ClearCurves();
            string name;
            for (int i = 0; i < _yAvg.Length; i++)
            {
                if (CurveNames != null && CurveNames.Length > i) name = CurveNames[i];
                else name = i.ToString();
                //
                Color color = DarkTheme.DefaultCurveColor(colors[i % colors.Length]);
                PlotCurve curve = new PlotCurve(name, _xAvg, _yAvg[i], color);
                curve.SymbolSize = 8;
                curve.SymbolFilled = false;
                plotView.AddCurve(curve);
            }
            plotView.PlotLegend.Visible = CurveNames != null && CurveNames.Length > 1;
            plotView.XAxis.Title = XAxisTitle;
            plotView.YAxis.Title = YAxisTitle;
            // Add 0,0 point
            plotView.XAxis.FixedMin = StartPlotAtZero ? 0 : null;
            plotView.YAxis.FixedMin = StartPlotAtZero ? 0 : null;
            plotView.RestoreDefaultScale();
        }

        
    }
}
