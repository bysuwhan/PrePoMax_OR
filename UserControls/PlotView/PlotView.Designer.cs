// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

namespace UserControls
{
    partial class PlotView
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.cmsPlot = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.tsmiCopy = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiSaveImageAs = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiShowPointValues = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiUnZoom = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiUndoAllZoomPan = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiSetScaleToDefault = new System.Windows.Forms.ToolStripMenuItem();
            this.ttPointValue = new System.Windows.Forms.ToolTip(this.components);
            this.sfdImage = new System.Windows.Forms.SaveFileDialog();
            this.cmsPlot.SuspendLayout();
            this.SuspendLayout();
            // 
            // cmsPlot
            // 
            this.cmsPlot.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tsmiCopy,
            this.tsmiSaveImageAs,
            this.tsmiShowPointValues,
            this.tsmiUnZoom,
            this.tsmiUndoAllZoomPan,
            this.tsmiSetScaleToDefault});
            this.cmsPlot.Name = "cmsPlot";
            this.cmsPlot.Size = new System.Drawing.Size(181, 136);
            // 
            // tsmiCopy
            // 
            this.tsmiCopy.Name = "tsmiCopy";
            this.tsmiCopy.Size = new System.Drawing.Size(180, 22);
            this.tsmiCopy.Text = "Copy";
            this.tsmiCopy.Click += new System.EventHandler(this.tsmiCopy_Click);
            // 
            // tsmiSaveImageAs
            // 
            this.tsmiSaveImageAs.Name = "tsmiSaveImageAs";
            this.tsmiSaveImageAs.Size = new System.Drawing.Size(180, 22);
            this.tsmiSaveImageAs.Text = "Save Image As...";
            this.tsmiSaveImageAs.Click += new System.EventHandler(this.tsmiSaveImageAs_Click);
            // 
            // tsmiShowPointValues
            // 
            this.tsmiShowPointValues.CheckOnClick = true;
            this.tsmiShowPointValues.Name = "tsmiShowPointValues";
            this.tsmiShowPointValues.Size = new System.Drawing.Size(180, 22);
            this.tsmiShowPointValues.Text = "Show Point Values";
            // 
            // tsmiUnZoom
            // 
            this.tsmiUnZoom.Name = "tsmiUnZoom";
            this.tsmiUnZoom.Size = new System.Drawing.Size(180, 22);
            this.tsmiUnZoom.Text = "Un-Zoom";
            this.tsmiUnZoom.Click += new System.EventHandler(this.tsmiUnZoom_Click);
            // 
            // tsmiUndoAllZoomPan
            // 
            this.tsmiUndoAllZoomPan.Name = "tsmiUndoAllZoomPan";
            this.tsmiUndoAllZoomPan.Size = new System.Drawing.Size(180, 22);
            this.tsmiUndoAllZoomPan.Text = "Undo All Zoom/Pan";
            this.tsmiUndoAllZoomPan.Click += new System.EventHandler(this.tsmiUndoAllZoomPan_Click);
            // 
            // tsmiSetScaleToDefault
            // 
            this.tsmiSetScaleToDefault.Name = "tsmiSetScaleToDefault";
            this.tsmiSetScaleToDefault.Size = new System.Drawing.Size(180, 22);
            this.tsmiSetScaleToDefault.Text = "Set Scale to Default";
            this.tsmiSetScaleToDefault.Click += new System.EventHandler(this.tsmiSetScaleToDefault_Click);
            // 
            // sfdImage
            // 
            this.sfdImage.DefaultExt = "png";
            this.sfdImage.Filter = "PNG image|*.png|JPEG image|*.jpg;*.jpeg|GIF image|*.gif|TIFF image|*.tif;*.tiff|B" +
    "MP image|*.bmp|SVG drawing|*.svg";
            this.sfdImage.Title = "Save Image As";
            // 
            // PlotView
            // 
            this.Name = "PlotView";
            this.cmsPlot.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.ContextMenuStrip cmsPlot;
        private System.Windows.Forms.ToolStripMenuItem tsmiCopy;
        private System.Windows.Forms.ToolStripMenuItem tsmiSaveImageAs;
        private System.Windows.Forms.ToolStripMenuItem tsmiShowPointValues;
        private System.Windows.Forms.ToolStripMenuItem tsmiUnZoom;
        private System.Windows.Forms.ToolStripMenuItem tsmiUndoAllZoomPan;
        private System.Windows.Forms.ToolStripMenuItem tsmiSetScaleToDefault;
        private System.Windows.Forms.ToolTip ttPointValue;
        private System.Windows.Forms.SaveFileDialog sfdImage;
    }
}
