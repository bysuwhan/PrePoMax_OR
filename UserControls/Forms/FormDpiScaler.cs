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
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CaeGlobals;

namespace UserControls
{
    public static class FormDpiScaler
    {
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hMonitor, int dpiType, out uint dpiX, out uint dpiY);


        // Variables                                                                                                                
        private static readonly ConditionalWeakTable<Form, object> _attachedForms = new ConditionalWeakTable<Form, object>();
        private static readonly HashSet<Form> _formsBeingScaled = new HashSet<Form>();
        private static readonly ConditionalWeakTable<Control, object> _containerBounds =
            new ConditionalWeakTable<Control, object>();
        private static readonly ConditionalWeakTable<GroupBox, object> _groupBoxOrigins =
            new ConditionalWeakTable<GroupBox, object>();
        private static readonly ConditionalWeakTable<ButtonBase, Tuple<Image, Image>> _buttonImages =
            new ConditionalWeakTable<ButtonBase, Tuple<Image, Image>>();


        // Methods                                                                                                                  
        public static void Attach(Form form)
        {
            if (!_attachedForms.TryGetValue(form, out _))
            {
                _attachedForms.Add(form, form.DeviceDpi);
                form.DpiChanged += Form_DpiChanged;
                form.Load += Form_Load;
                form.VisibleChanged += (_, _) =>
                {
                    if (form.Visible) UiTranslation.Apply(form);
                };
                form.ResizeEnd += Form_AtRest;
                form.Shown += Form_AtRest;
            }
            SetContainerBounds(form);
            SetGroupBoxOrigins(form);
        }
        private static void Form_AtRest(object sender, EventArgs e)
        {
            SetGroupBoxOrigins((Form)sender);
        }
        private static void Form_Load(object sender, EventArgs e)
        {
            Form form = (Form)sender;
            // A control without a handle measured its text for the DPI the form was created at
            if (_attachedForms.TryGetValue(form, out object attachedDpi) && (int)attachedDpi != form.DeviceDpi)
                DpiScaledForm.LayoutControls(form);
            SetContainerBounds(form);
            SetGroupBoxOrigins(form);
            ScaleButtonImages(form);
            SetDpiOfDisplay(form);
        }
        // A form that moves its controls by code after it was scaled has to tell their new bounds for the next scaling
        public static void UpdateBounds(Form form)
        {
            SetContainerBounds(form);
            SetGroupBoxOrigins(form);
        }
        // A form that is shown gets the DPI of its owner and keeps it on a display of another DPI until it is moved
        private static void SetDpiOfDisplay(Form form)
        {
            IntPtr monitor = MonitorFromWindow(form.Handle, 0);
            if (GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0 || dpi == form.DeviceDpi) return;
            //
            Point location = form.Location;
            form.Location = new Point(location.X + 1, location.Y);
            if (form.StartPosition == FormStartPosition.Manual) form.SetLocationInsideWorkingArea(location);
            else form.Location = location;
        }
        public static void ScaleButtonImages(Control control)
        {
            float factor = control.DeviceDpi / 96F;
            List<Control> controls = new List<Control>();
            AddControls(control, controls);
            //
            foreach (Control child in controls)
            {
                if (child is ButtonBase button && button.Image != null)
                {
                    Image image = button.Image;
                    if (_buttonImages.TryGetValue(button, out Tuple<Image, Image> images))
                    {
                        if (image == images.Item2) image = images.Item1;
                    }
                    else if (factor == 1 && !SvgIcons.HasDrawing(image)) continue;
                    //
                    SetButtonImage(button, image, factor);
                }
            }
        }
        public static void SetButtonImage(ButtonBase button, Image image)
        {
            float factor = button.DeviceDpi / 96F;
            bool unchanged = factor == 1 && !_buttonImages.TryGetValue(button, out _) && !SvgIcons.HasDrawing(image);
            if (unchanged) button.Image = image;
            else SetButtonImage(button, image, factor);
        }
        private static void SetButtonImage(ButtonBase button, Image image, float factor)
        {
            Image scaledImage = image;
            int width = image == null ? 0 : (int)Math.Round(image.Width * factor);
            int height = image == null ? 0 : (int)Math.Round(image.Height * factor);
            if (SvgIcons.HasDrawing(image)) scaledImage = SvgIcons.GetImage(image, new Size(width, height));
            else if (factor != 1 && image != null)
            {
                Bitmap bitmap = new Bitmap(width, height);
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    graphics.DrawImage(image, 0, 0, width, height);
                }
                scaledImage = bitmap;
            }
            _buttonImages.Remove(button);
            _buttonImages.Add(button, new Tuple<Image, Image>(image, scaledImage));
            button.Image = scaledImage;
        }
        // A container in a form, as a property grid, can come to the change with bounds that are already changed, so its
        // size and the distances it keeps to its parent are taken while the form is at rest: the left and top distance
        // and the size in the rectangle, the right and bottom distance in the padding
        private static void SetContainerBounds(Form form)
        {
            foreach (Control control in GetContainers(form))
            {
                Size size = control.Parent.ClientSize;
                Tuple<Rectangle, Padding> bounds = new Tuple<Rectangle, Padding>(
                    control.Bounds, new Padding(0, 0, size.Width - control.Right, size.Height - control.Bottom));
                _containerBounds.Remove(control);
                _containerBounds.Add(control, bounds);
            }
        }
        // A group box places its controls in its display area, which follows its font, and its font follows the DPI
        // before the form is told of the change, so a control can come to the change moved by that difference; the
        // display area and the bounds of the controls are taken while the form is at rest
        private static void SetGroupBoxOrigins(Control control)
        {
            List<Control> controls = new List<Control>();
            AddControls(control, controls);
            foreach (Control child in controls)
            {
                if (child is GroupBox groupBox)
                {
                    Dictionary<Control, Rectangle> bounds = new Dictionary<Control, Rectangle>();
                    foreach (Control groupBoxChild in groupBox.Controls) bounds.Add(groupBoxChild, groupBoxChild.Bounds);
                    _groupBoxOrigins.Remove(groupBox);
                    _groupBoxOrigins.Add(groupBox, new Tuple<Rectangle, Dictionary<Control, Rectangle>>(
                        groupBox.DisplayRectangle, bounds));
                }
            }
        }
        private static void RestoreGroupBoxControls(List<Control> controls)
        {
            foreach (Control control in controls)
            {
                if (control is GroupBox groupBox && _groupBoxOrigins.TryGetValue(groupBox, out object value))
                {
                    groupBox.PerformLayout();
                    var origin = (Tuple<Rectangle, Dictionary<Control, Rectangle>>)value;
                    Rectangle oldArea = origin.Item1;
                    Rectangle newArea = groupBox.DisplayRectangle;
                    if (newArea == oldArea) continue;
                    //
                    int left = newArea.Left - oldArea.Left;
                    int right = newArea.Right - oldArea.Right;
                    int top = newArea.Top - oldArea.Top;
                    int bottom = newArea.Bottom - oldArea.Bottom;
                    foreach (Control child in groupBox.Controls)
                    {
                        if (child.Dock != DockStyle.None || !origin.Item2.TryGetValue(child, out Rectangle old)) continue;
                        //
                        AnchorStyles anchor = child.Anchor;
                        bool anchorRight = (anchor & AnchorStyles.Right) != 0;
                        bool anchorBottom = (anchor & AnchorStyles.Bottom) != 0;
                        int childLeft = child.Left;
                        int childRight = child.Right;
                        int childTop = child.Top;
                        int childBottom = child.Bottom;
                        // Only an edge that is where the moved display area puts it is set back
                        if (left != 0 && childLeft == old.Left + left)
                        {
                            childLeft = old.Left;
                            if (!anchorRight) childRight = childLeft + child.Width;
                        }
                        if (anchorRight && right != 0 && childRight == old.Right + right) childRight = old.Right;
                        if (top != 0 && childTop == old.Top + top)
                        {
                            childTop = old.Top;
                            if (!anchorBottom) childBottom = childTop + child.Height;
                        }
                        if (anchorBottom && bottom != 0 && childBottom == old.Bottom + bottom) childBottom = old.Bottom;
                        child.Bounds = Rectangle.FromLTRB(childLeft, childTop, childRight, childBottom);
                    }
                }
            }
        }
        private static List<Control> GetContainers(Form form)
        {
            List<Control> containers = new List<Control>();
            AddContainers(form, containers);
            return containers;
        }
        private static void AddContainers(Control control, List<Control> containers)
        {
            foreach (Control child in control.Controls)
            {
                if (child is ContainerControl)
                {
                    if (child.Dock == DockStyle.None) containers.Add(child);
                }
                else AddContainers(child, containers);
            }
        }
        private static void ScaleContainerBounds(Control control, SizeF factor)
        {
            if (!_containerBounds.TryGetValue(control, out object value)) return;
            //
            Tuple<Rectangle, Padding> bounds = (Tuple<Rectangle, Padding>)value;
            Rectangle rectangle = new Rectangle((int)Math.Round(bounds.Item1.X * factor.Width),
                                                (int)Math.Round(bounds.Item1.Y * factor.Height),
                                                (int)Math.Round(bounds.Item1.Width * factor.Width),
                                                (int)Math.Round(bounds.Item1.Height * factor.Height));
            Padding padding = new Padding(0, 0, (int)Math.Round(bounds.Item2.Right * factor.Width),
                                          (int)Math.Round(bounds.Item2.Bottom * factor.Height));
            _containerBounds.Remove(control);
            _containerBounds.Add(control, new Tuple<Rectangle, Padding>(rectangle, padding));
        }
        private static bool TryGetContainerBounds(Control control, out Rectangle rectangle)
        {
            rectangle = Rectangle.Empty;
            if (control.Parent == null || !_containerBounds.TryGetValue(control, out object value)) return false;
            //
            Tuple<Rectangle, Padding> bounds = (Tuple<Rectangle, Padding>)value;
            Size size = control.Parent.ClientSize;
            AnchorStyles anchor = control.Anchor;
            bool left = (anchor & AnchorStyles.Left) != 0;
            bool right = (anchor & AnchorStyles.Right) != 0;
            bool top = (anchor & AnchorStyles.Top) != 0;
            bool bottom = (anchor & AnchorStyles.Bottom) != 0;
            //
            rectangle = bounds.Item1;
            if (left && right) rectangle.Width = size.Width - rectangle.X - bounds.Item2.Right;
            else if (right) rectangle.X = size.Width - bounds.Item2.Right - rectangle.Width;
            else if (!left) rectangle.X = control.Left;
            if (top && bottom) rectangle.Height = size.Height - rectangle.Y - bounds.Item2.Bottom;
            else if (bottom) rectangle.Y = size.Height - bounds.Item2.Bottom - rectangle.Height;
            else if (!top) rectangle.Y = control.Top;
            return true;
        }
        // The scaling of the framework applies the anchors of the controls twice, so the form is scaled here: the fonts by
        // the ratio of the DPI and, with the layout suspended, the bounds by the ratio of the measured fonts
        private static void Form_DpiChanged(object sender, DpiChangedEventArgs e)
        {
            Form form = (Form)sender;
            e.Cancel = true;
            if (e.DeviceDpiNew == e.DeviceDpiOld) return;
            // Setting the bounds of a form can change its DPI once more, as for a hidden form on another display than its
            // owner. That change arrives while this one is applied and is applied after it
            if (_formsBeingScaled.Contains(form)) return;
            //
            _formsBeingScaled.Add(form);
            try
            {
                ScaleFormToDpi(form, e.DeviceDpiOld, e.DeviceDpiNew, false);
                form.Location = e.SuggestedRectangle.Location;
                int deviceDpi = e.DeviceDpiNew;
                for (int i = 0; i < 3 && form.DeviceDpi != deviceDpi; i++)
                {
                    int deviceDpiNew = form.DeviceDpi;
                    ScaleFormToDpi(form, deviceDpi, deviceDpiNew, true);
                    deviceDpi = deviceDpiNew;
                }
            }
            finally
            {
                _formsBeingScaled.Remove(form);
            }
        }
        private static void ScaleFormToDpi(Form form, int deviceDpiOld, int deviceDpiNew, bool afterAnotherChange)
        {
            float fontFactor = (float)deviceDpiNew / deviceDpiOld;
            bool scaleBounds = form.AutoScaleMode == AutoScaleMode.Font;
            SizeF oldDimensions = form.CurrentAutoScaleDimensions;
            Size oldSize = form.Size;
            Size oldMinimumSize = form.MinimumSize;
            Size oldMaximumSize = form.MaximumSize;
            // The frame of the window follows the DPI and took its growth from the client area, which moved the anchored
            // controls
            Size oldClientSize;
            if (afterAnotherChange) oldClientSize = form.ClientSize;
            else oldClientSize = DpiScaledForm.GetClientSizeAtDpi(form, oldSize, deviceDpiOld);
            // A form that is not scaled yet keeps its client area for its later scaling
            bool scaleClientSize = form.WindowState == FormWindowState.Normal;
            if (scaleClientSize)
            {
                form.MinimumSize = Size.Empty;
                form.MaximumSize = Size.Empty;
                int deviceDpi = form.DeviceDpi;
                form.ClientSize = oldClientSize;
                // The new size can change the DPI of the window and with it the frame, which the size was made for
                if (form.DeviceDpi != deviceDpi) form.ClientSize = oldClientSize;
            }
            if (form is DpiScaledForm dpiScaledForm) dpiScaledForm.RaiseDpiScaling();
            //
            List<Control> controls = new List<Control>();
            AddControls(form, controls);
            if (scaleBounds) RestoreGroupBoxControls(controls);
            List<Control> containers = GetContainers(form);
            Dictionary<ContainerControl, AutoScaleMode> modes = new Dictionary<ContainerControl, AutoScaleMode>();
            foreach (Control control in controls)
            {
                if (control is ContainerControl container) modes.Add(container, container.AutoScaleMode);
            }
            //
            for (int i = controls.Count - 1; i >= 0; i--) controls[i].SuspendLayout();
            try
            {
                foreach (var entry in modes) entry.Key.AutoScaleMode = entry.Key == form ? AutoScaleMode.None : AutoScaleMode.Inherit;
                //
                // The framework scales the font of a control that has its own when the control is told of the change
                form.Font = new Font(form.Font.FontFamily, form.Font.SizeInPoints * fontFactor, form.Font.Style);
                //
                if (scaleBounds)
                {
                    form.AutoScaleMode = AutoScaleMode.Font;
                    SizeF newDimensions = form.CurrentAutoScaleDimensions;
                    form.AutoScaleMode = AutoScaleMode.None;
                    form.MinimumSize = Size.Empty;
                    form.MaximumSize = Size.Empty;
                    SizeF factor = new SizeF(newDimensions.Width / oldDimensions.Width, newDimensions.Height / oldDimensions.Height);
                    if (form is DpiScaledForm)
                        factor.Width = DpiScaledForm.GetWidthFactor(newDimensions.Width, deviceDpiNew) /
                                       DpiScaledForm.GetWidthFactor(oldDimensions.Width, deviceDpiOld);
                    form.Scale(factor);
                    if (scaleClientSize)
                        form.ClientSize = new Size((int)Math.Round(oldClientSize.Width * factor.Width),
                                                   (int)Math.Round(oldClientSize.Height * factor.Height));
                    //
                    foreach (Control container in containers)
                    {
                        ScaleContainerBounds(container, factor);
                        if (TryGetContainerBounds(container, out Rectangle bounds)) container.Bounds = bounds;
                    }
                }
                //
                foreach (var entry in modes)
                {
                    entry.Key.AutoScaleMode = entry.Value;
                    if (entry.Value == AutoScaleMode.Font) entry.Key.AutoScaleDimensions = entry.Key.CurrentAutoScaleDimensions;
                }
            }
            finally
            {
                // The distances an anchored control keeps to its parent are of the old scale
                foreach (Control control in controls)
                {
                    if (control != form) ResetAnchorDistances(control);
                }
                foreach (Control control in controls) control.ResumeLayout(false);
            }
            if (scaleBounds || scaleClientSize)
            {
                form.MinimumSize = ScaleSize(oldMinimumSize, oldSize, form.Size);
                form.MaximumSize = ScaleSize(oldMaximumSize, oldSize, form.Size);
            }
            for (int i = controls.Count - 1; i >= 0; i--) controls[i].PerformLayout();
            ScaleButtonImages(form);
            SetGroupBoxOrigins(form);
            // A container scales its parts once more when it is told of the change, and lays them out on a resize
            if (form.IsHandleCreated && scaleBounds) form.BeginInvoke(new Action(() => LayoutContainers(form, containers)));
        }
        private static void LayoutContainers(Form form, List<Control> containers)
        {
            if (form.IsDisposed) return;
            //
            foreach (Control container in containers)
            {
                if (!TryGetContainerBounds(container, out Rectangle bounds)) continue;
                //
                AnchorStyles anchor = container.Anchor;
                container.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                container.Bounds = new Rectangle(bounds.X, bounds.Y, bounds.Width + 1, bounds.Height + 1);
                container.Bounds = bounds;
                container.Anchor = anchor;
            }
            LayoutPropertyGrids(form);
        }
        // The description pane of a property grid places its text only when its font changes, before the scaling
        internal static void LayoutPropertyGrids(Form form)
        {
            List<Control> controls = new List<Control>();
            AddControls(form, controls);
            foreach (Control control in controls)
            {
                if (control is PropertyGrid)
                {
                    foreach (Control child in control.Controls)
                    {
                        FieldInfo field = child.GetType().GetField("_needUpdateUIWithFont",
                                                                   BindingFlags.Instance | BindingFlags.NonPublic);
                        if (field != null) field.SetValue(child, true);
                        child.PerformLayout();
                    }
                }
            }
        }
        internal static void ResetAnchorDistances(Control control)
        {
            if (control.Dock != DockStyle.None || control.Anchor == (AnchorStyles.Top | AnchorStyles.Left)) return;
            //
            AnchorStyles anchor = control.Anchor;
            control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            control.Anchor = anchor;
        }
        internal static Size ScaleSize(Size size, Size oldFormSize, Size newFormSize)
        {
            return new Size((int)Math.Round((double)size.Width * newFormSize.Width / oldFormSize.Width),
                            (int)Math.Round((double)size.Height * newFormSize.Height / oldFormSize.Height));
        }
        private static void AddControls(Control control, List<Control> controls)
        {
            controls.Add(control);
            foreach (Control child in control.Controls) AddControls(child, controls);
        }
    }
}
