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
    partial class XYPlot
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
            this.panPlot = new System.Windows.Forms.Panel();
            this.btnClose = new System.Windows.Forms.Button();
            this.plotView = new UserControls.PlotView();
            this.cmsCurves = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.tssCurves = new System.Windows.Forms.ToolStripSeparator();
            this.tsmiDeleteCurve = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiDeleteAllCurves = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiResetSettings = new System.Windows.Forms.ToolStripMenuItem();
            this.tsmiResetAll = new System.Windows.Forms.ToolStripMenuItem();
            this.panPlot.SuspendLayout();
            this.cmsCurves.SuspendLayout();
            this.SuspendLayout();
            //
            // panPlot
            //
            this.panPlot.BackColor = System.Drawing.Color.White;
            this.panPlot.Controls.Add(this.btnClose);
            this.panPlot.Controls.Add(this.plotView);
            this.panPlot.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panPlot.Location = new System.Drawing.Point(2, 2);
            this.panPlot.Name = "panPlot";
            this.panPlot.Size = new System.Drawing.Size(396, 246);
            this.panPlot.TabIndex = 0;
            //
            // btnClose
            //
            this.btnClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnClose.BackColor = System.Drawing.Color.White;
            this.btnClose.FlatAppearance.BorderColor = System.Drawing.Color.White;
            this.btnClose.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(241)))), ((int)(((byte)(112)))), ((int)(((byte)(122)))));
            this.btnClose.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(17)))), ((int)(((byte)(35)))));
            this.btnClose.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnClose.Image = global::UserControls.Properties.Resources.Close;
            this.btnClose.Location = new System.Drawing.Point(372, 2);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(22, 22);
            this.btnClose.TabIndex = 1;
            this.btnClose.TabStop = false;
            this.btnClose.UseVisualStyleBackColor = false;
            this.btnClose.Visible = false;
            this.btnClose.Click += new System.EventHandler(this.btnClose_Click);
            this.btnClose.MouseEnter += new System.EventHandler(this.btnClose_MouseEnter);
            this.btnClose.MouseLeave += new System.EventHandler(this.btnClose_MouseLeave);
            //
            // plotView
            //
            this.plotView.BackColor = System.Drawing.Color.White;
            this.plotView.Dock = System.Windows.Forms.DockStyle.Fill;
            this.plotView.Location = new System.Drawing.Point(0, 0);
            this.plotView.Name = "plotView";
            this.plotView.ShowPointValues = true;
            this.plotView.ShowSaveImageItem = false;
            this.plotView.Size = new System.Drawing.Size(396, 246);
            this.plotView.TabIndex = 0;
            //
            // cmsCurves
            //
            this.cmsCurves.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.tssCurves,
            this.tsmiDeleteCurve,
            this.tsmiDeleteAllCurves,
            this.tsmiResetSettings,
            this.tsmiResetAll});
            this.cmsCurves.Name = "cmsCurves";
            this.cmsCurves.Size = new System.Drawing.Size(166, 98);
            //
            // tssCurves
            //
            this.tssCurves.Name = "tssCurves";
            this.tssCurves.Size = new System.Drawing.Size(162, 6);
            //
            // tsmiDeleteCurve
            //
            this.tsmiDeleteCurve.Name = "tsmiDeleteCurve";
            this.tsmiDeleteCurve.Size = new System.Drawing.Size(165, 22);
            this.tsmiDeleteCurve.Text = "Delete Curve";
            this.tsmiDeleteCurve.Click += new System.EventHandler(this.DeleteCurve_Click);
            //
            // tsmiDeleteAllCurves
            //
            this.tsmiDeleteAllCurves.Name = "tsmiDeleteAllCurves";
            this.tsmiDeleteAllCurves.Size = new System.Drawing.Size(165, 22);
            this.tsmiDeleteAllCurves.Text = "Delete All Curves";
            this.tsmiDeleteAllCurves.Click += new System.EventHandler(this.DeleteAllCurves_Click);
            //
            // tsmiResetSettings
            //
            this.tsmiResetSettings.Name = "tsmiResetSettings";
            this.tsmiResetSettings.Size = new System.Drawing.Size(165, 22);
            this.tsmiResetSettings.Text = "Reset Settings";
            this.tsmiResetSettings.Click += new System.EventHandler(this.ResetSettings_Click);
            //
            // tsmiResetAll
            //
            this.tsmiResetAll.Name = "tsmiResetAll";
            this.tsmiResetAll.Size = new System.Drawing.Size(165, 22);
            this.tsmiResetAll.Text = "Reset All";
            this.tsmiResetAll.Click += new System.EventHandler(this.ResetAll_Click);
            //
            // XYPlot
            //
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.White;
            this.Controls.Add(this.panPlot);
            this.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.Margin = new System.Windows.Forms.Padding(2);
            this.Name = "XYPlot";
            this.Padding = new System.Windows.Forms.Padding(2);
            this.Size = new System.Drawing.Size(400, 250);
            this.panPlot.ResumeLayout(false);
            this.cmsCurves.ResumeLayout(false);
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.Panel panPlot;
        private System.Windows.Forms.Button btnClose;
        private UserControls.PlotView plotView;
        private System.Windows.Forms.ContextMenuStrip cmsCurves;
        private System.Windows.Forms.ToolStripSeparator tssCurves;
        private System.Windows.Forms.ToolStripMenuItem tsmiDeleteCurve;
        private System.Windows.Forms.ToolStripMenuItem tsmiDeleteAllCurves;
        private System.Windows.Forms.ToolStripMenuItem tsmiResetSettings;
        private System.Windows.Forms.ToolStripMenuItem tsmiResetAll;
    }
}
