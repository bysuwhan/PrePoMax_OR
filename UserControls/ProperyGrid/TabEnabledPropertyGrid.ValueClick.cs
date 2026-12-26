// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace UserControls
{
    public partial class TabEnabledPropertyGrid
    {
        // Labels receive mouse messages on the grid view, separately from the in-place editor.
        // The first click selects the row. Keep native double-clicks for categories and expanders.
        private sealed class LabelClickWindow : NativeWindow
        {
            private const int WM_LBUTTONDBLCLK = 0x0203;
            private readonly TabEnabledPropertyGrid _grid;

            internal LabelClickWindow(TabEnabledPropertyGrid grid, Control view)
            {
                _grid = grid;
                view.HandleCreated += (sender, e) => AssignHandle(view.Handle);
                if (view.IsHandleCreated) AssignHandle(view.Handle);
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_LBUTTONDBLCLK &&
                    _grid.SelectedGridItem is { GridItemType: GridItemType.Property, Expandable: false })
                    return;

                base.WndProc(ref m);
            }
        }

        // WinForms cycles standard values before a managed DoubleClick event can cancel the change.
        // Intercept only the value editor, leaving labels, expanders and the arrow button alone.
        private sealed class ValueClickWindow : NativeWindow
        {
            private const int WM_LBUTTONDOWN = 0x0201;
            private const int WM_LBUTTONDBLCLK = 0x0203;
            private readonly TabEnabledPropertyGrid _grid;
            private readonly Control _view;
            private readonly FieldInfo _dropDownButton;
            private readonly FieldInfo _rowSelectTime;
            private readonly FieldInfo _rowSelectPos;

            internal ValueClickWindow(TabEnabledPropertyGrid grid)
            {
                _grid = grid;
                _view = grid.GetGridView();
                _ = new LabelClickWindow(grid, _view);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                Type type = _view.GetType();
                _dropDownButton = type.GetField("_dropDownButton", flags);
                _rowSelectTime = type.GetField("_rowSelectTime", flags);
                _rowSelectPos = type.GetField("_rowSelectPos", flags);
                _view.ControlAdded += (sender, e) => Attach(e.Control);
                foreach (Control control in _view.Controls) Attach(control);
            }

            private void Attach(Control control)
            {
                if (control is not TextBox editor) return;
                editor.HandleCreated += (sender, e) => AssignHandle(editor.Handle);
                if (editor.IsHandleCreated) AssignHandle(editor.Handle);
            }

            // When the first click selected a different row, the second lands on a different
            // HWND. Match PropertyGridView.OnEditMouseDown's double-click check for that case.
            private bool IsSecondClick(IntPtr location)
            {
                if (_rowSelectTime?.GetValue(_view) is not long ticks || ticks == 0 ||
                    DateTime.Now.Ticks - ticks >= SystemInformation.DoubleClickTime * TimeSpan.TicksPerMillisecond ||
                    _rowSelectPos?.GetValue(_view) is not Point first) return false;

                Point current = Control.FromHandle(Handle).PointToScreen(new Point((int)location));
                Size size = SystemInformation.DoubleClickSize;
                return Math.Abs(current.X - first.X) < size.Width && Math.Abs(current.Y - first.Y) < size.Height;
            }

            protected override void WndProc(ref Message m)
            {
                if ((m.Msg == WM_LBUTTONDBLCLK || (m.Msg == WM_LBUTTONDOWN && IsSecondClick(m.LParam))) &&
                    _dropDownButton?.GetValue(_view) is Button { Visible: true, Enabled: true } button &&
                    _grid.SelectedGridItem is GridItem item)
                {
                    _rowSelectTime?.SetValue(_view, 0L);
                    if (!_grid.ReadOnly && item.PropertyDescriptor?.IsReadOnly == false)
                    {
                        _grid.BeginInvoke(() =>
                        {
                            if (!_grid.IsDisposed && _grid.SelectedGridItem == item && button.Visible)
                                button.PerformClick();
                        });
                    }
                    return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
