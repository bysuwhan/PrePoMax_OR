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
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace UserControls
{
    public class ListViewItemCollectionWithEvents : ListView.ListViewItemCollection
    {
        // Variables                                                                                                                
        private ListView parent;


        // Constructor                                                                                                              
        public ListViewItemCollectionWithEvents(ListView owner)
            : base(owner)
        {
            parent = owner;
        }


        // Methods                                                                                                                  
        public new ListViewItem Add(ListViewItem listViewItem)
        {
            base.Add(listViewItem);
            ((ListViewWithSelection)parent).ItemAdded(listViewItem);
            return listViewItem;
        }
        public new ListViewItem[] AddRange(ListViewItem[] listViewItems)
        {
            base.AddRange(listViewItems);
            ((ListViewWithSelection)parent).ItemRangeAdded(listViewItems);
            return listViewItems;
        }
        public new ListViewItem Remove(ListViewItem listViewItem)
        {
            base.Remove(listViewItem);
            ((ListViewWithSelection)parent).ItemRemoved(listViewItem);
            return listViewItem;
        }
        public new ListViewItem RemoveAt(int index)
        {
            ListViewItem listViewItem = this[index];
            base.RemoveAt(index);
            ((ListViewWithSelection)parent).ItemRemovedAt(index, listViewItem);
            return listViewItem;
        }
    }

    public partial class ListViewWithSelection : ListView
    {
        // Delegates
        public delegate void ListViewItemAddedDelegate(ListViewItem item);
        public delegate void ListViewItemRangeAddedDelegate(ListViewItem[] item);
        public delegate void ListViewItemRemovedDelegate(ListViewItem item);
        public delegate void ListViewItemRemovedAtDelegate(int index, ListViewItem item);
        

        // Variables                                                                                                                
        private bool _disableMouse;
        private bool _resizeNeeded;
        private int _contentWidth;
        private bool _resizingColumns;
        private ListViewItem _prevSelectedItem;
        private Color[] _prevSelectedItemsColors;
        private Color _mouseOverColor = Color.FromArgb((int)(SystemColors.Highlight.R + (255 - SystemColors.Highlight.R) * 0.8),
                                                       (int)(SystemColors.Highlight.G + (255 - SystemColors.Highlight.G) * 0.8),
                                                       (int)(SystemColors.Highlight.B + (255 - SystemColors.Highlight.B) * 0.8));
        private ListViewItem _prevMouseOverItem;
        private Color[] _prevMouseOverNodeColors;
        private int _selectionChangeCount;
        public new ListViewItemCollectionWithEvents Items;


        // Properties                                                                                                               
        public bool DisableMouse { get { return _disableMouse; } set { _disableMouse = value; } }
        public Color MouseOverColor
        {
            get { return _mouseOverColor; }
            set { _mouseOverColor = value; }
        }

        public List<ListViewItem> PossiblySelectedItems
        {
            get 
            {
                if (base.SelectedItems.Count > 0)
                {
                    List<ListViewItem> list = new List<ListViewItem>();
                    foreach (ListViewItem item in base.SelectedItems) list.Add(item);
                    return list;
                }
                else if (_prevSelectedItem != null)
                {
                    List<ListViewItem> list = new List<ListViewItem>() { _prevSelectedItem };
                    return list;
                }
                return new List<ListViewItem>();
            }
        }


        // Events                                                                                                                   
        public event ListViewItemAddedDelegate ItemAddedEvent;
        public event ListViewItemRangeAddedDelegate ItemRangeAddedEvent;
        public event ListViewItemRemovedDelegate ItemRemovedEvent;
        public event ListViewItemRemovedAtDelegate ItemRemovedAtEvent;


        // Constructor                                                                                                              
        public ListViewWithSelection()
        {
            InitializeComponent();
            // Activate double buffering
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            //
            DoubleBuffered = true;
            //
            _disableMouse = false;
            _resizeNeeded = true;
            Items = new ListViewItemCollectionWithEvents(this);
        }


        // Methods                                                                                                                  
        protected override void WndProc(ref Message m)
        {
            // Keeps the selection at all times - even if clicked outside client area
            // Swallow mouse messages that are not in the client area
            if (m.Msg >= 0x201 && m.Msg <= 0x209)
            {
                // Eat left and right mouse clicks
                if (_disableMouse) return;
                //
                Point pos = new Point(m.LParam.ToInt32());
                var hit = this.HitTest(pos);
                switch (hit.Location)
                {
                    case ListViewHitTestLocations.AboveClientArea:
                    case ListViewHitTestLocations.BelowClientArea:
                    case ListViewHitTestLocations.LeftOfClientArea:
                    case ListViewHitTestLocations.RightOfClientArea:
                    case ListViewHitTestLocations.None:
                        return;
                }
            }
            else if (m.Msg == 0x0F) // WM_PAINT
            {
                ResizeColumnHeaders();
            }
            //
            // The string overload of Items.Add and Items.Clear bypass the collection's item events.
            const int LVM_INSERTITEMW = 0x104D;
            const int LVM_DELETEALLITEMS = 0x1009;
            if (m.Msg == LVM_INSERTITEMW || m.Msg == LVM_DELETEALLITEMS) _resizeNeeded = true;
            base.WndProc(ref m);
        }
        protected override void OnFontChanged(EventArgs e)
        {
            _resizeNeeded = true;
            base.OnFontChanged(e);
        }
        public void ResizeColumnHeaders()
        {
            // Adjusting the horizontal scrollbar can synchronously send another WM_PAINT.
            if (_resizingColumns || Columns.Count == 0) return;
            _resizingColumns = true;
            try { UpdateColumnWidths(); }
            finally { _resizingColumns = false; }
        }
        private void UpdateColumnWidths()
        {
            if (_resizeNeeded)
            {
                _resizeNeeded = false;
                for (int i = 0; i < Columns.Count - 1; i++) AutoResizeColumn(i, ColumnHeaderAutoResizeStyle.ColumnContent);
                Columns[Columns.Count - 1].Width = -1;
                _contentWidth = Columns[0].Width;
            }
            // Keep the native column divider at the edge, allowing horizontal scrolling for long names.
            if (Columns.Count == 1 && HeaderStyle == ColumnHeaderStyle.None && View == View.Details)
            {
                int width = Math.Max(ClientSize.Width, _contentWidth);
                if (Columns[0].Width != width) Columns[0].Width = width;
            }
        }
        internal void ItemAdded(ListViewItem listViewItem)
        {
            //ResizeColumnHeaders();
            _resizeNeeded = true;
            ItemAddedEvent?.Invoke(listViewItem);
        }
        internal void ItemRangeAdded(ListViewItem[] listViewItems)
        {
            //ResizeColumnHeaders();
            _resizeNeeded = true;
            ItemRangeAddedEvent?.Invoke(listViewItems);
        }
        internal void ItemRemoved(ListViewItem listViewItem)
        {
            //ResizeColumnHeaders();
            _resizeNeeded = true;
            ItemRemovedEvent?.Invoke(listViewItem);
        }
        internal void ItemRemovedAt(int index, ListViewItem listViewItem)
        {
            //ResizeColumnHeaders();
            _resizeNeeded = true;
            ItemRemovedAtEvent?.Invoke(index, listViewItem);
        }
        

        //https://stackoverflow.com/questions/2691726/how-can-i-remove-the-selection-border-on-a-listviewitem                       
        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            // One item should always be selected
            if (SelectedItems.Count > 0)
            {
                int selectionChange = ++_selectionChangeCount;
                base.OnSelectedIndexChanged(e);
                // A handler that pumps the messages lets a newer selection be shown before it returns
                if (selectionChange != _selectionChangeCount) return;
                //
                ClearMouseOverSelection();
                ClearPrevSelection();
                //
                if (Enabled)
                {
                    // Remove the selection and use color to show the previously selected item
                    foreach (ListViewItem item in SelectedItems)
                    {
                        _prevSelectedItem = item;
                        _prevSelectedItemsColors = GetOwnColors(item);
                        //
                        SetSelectionColors(item);
                        //
                        item.Selected = false;  // calls itself
                    }
                }
            }
            //
            Message m = Message.Create(this.Handle, 0x127, new IntPtr(0x10001), new IntPtr(0));
            this.WndProc(ref m);
            //
            UpdateMouseOverSelection();
        }
        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            Message m = Message.Create(this.Handle, 0x127, new IntPtr(0x10001), new IntPtr(0));
            this.WndProc(ref m);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            //Message m = Message.Create(this.Handle, 0x127, new IntPtr(0x10001), new IntPtr(0));
            //this.WndProc(ref m);
        }
        protected override void OnEnabledChanged(EventArgs e)
        {
            if (Enabled == false && _prevSelectedItem != null)
            {
                _prevSelectedItem.Selected = true;
            }
            base.OnEnabledChanged(e);
            UpdateDisabledAppearance();
        }
        private static void SetSelectionColors(ListViewItem item)
        {
            item.BackColor = DarkTheme.Enabled ? DarkTheme.Selection : SystemColors.Highlight;
            item.ForeColor = DarkTheme.Enabled ? Color.White : SystemColors.HighlightText;
        }
        // An item without its own colors gives the colors of the list. They are kept as not set, or the item would hold them
        // after the dark mode is switched
        private Color[] GetOwnColors(ListViewItem item)
        {
            return new Color[] { item.BackColor == BackColor ? Color.Empty : item.BackColor,
                                 item.ForeColor == ForeColor ? Color.Empty : item.ForeColor };
        }
        internal void RefreshSelectionColors()
        {
            if (_prevSelectedItem != null) SetSelectionColors(_prevSelectedItem);
        }
        internal void UpdateDisabledAppearance()
        {
            // The native disabled list uses the light system background even with a dark BackColor.
            bool paint = DarkTheme.Enabled && !Enabled && View == View.Details &&
                         HeaderStyle == ColumnHeaderStyle.None && Columns.Count == 1;
            if (paint == GetStyle(ControlStyles.UserPaint)) return;
            SetStyle(ControlStyles.UserPaint, paint);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (!GetStyle(ControlStyles.UserPaint))
            {
                base.OnPaint(e);
                return;
            }
            Graphics graphics = e.Graphics;
            graphics.Clear(DarkTheme.Input);
            int padding = LogicalToDeviceUnits(4);
            using (Brush highlight = new SolidBrush(DarkTheme.Hover))
            {
                foreach (ListViewItem item in Items)
                {
                    Rectangle row = item.Bounds;
                    if (row.Top >= e.ClipRectangle.Bottom) break;
                    if (!row.IntersectsWith(e.ClipRectangle)) continue;
                    if (item.Selected) graphics.FillRectangle(highlight, row);
                    row.Inflate(-padding, 0);
                    TextRenderer.DrawText(graphics, item.Text, item.Font, row, item.Selected ? DarkTheme.Text : DarkTheme.Muted,
                                          TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                          TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }
        //
        public ListViewItem SelectedItem
        {
            get
            {
                if (SelectedItems != null && SelectedItems.Count == 1)
                    return SelectedItems[0];
                else if (_prevSelectedItem != null) return _prevSelectedItem;
                else return null;
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            ClearMouseOverSelection();
            //
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            SetMouseOverItem(this.GetItemAt(e.X, e.Y));
            //
            base.OnMouseMove(e);    
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            ClearMouseOverSelection();
            //
            base.OnMouseLeave(e);
        }
        private void UpdateMouseOverSelection()
        {
            if (!Enabled || !IsHandleCreated) { ClearMouseOverSelection(); return; }
            //
            Point pos = PointToClient(MousePosition);
            if (ClientRectangle.Contains(pos)) SetMouseOverItem(this.GetItemAt(pos.X, pos.Y));
            else ClearMouseOverSelection();
        }
        private void SetMouseOverItem(ListViewItem item)
        {
            if (item != null && !item.Selected && item != _prevSelectedItem)
            {
                if (item != _prevMouseOverItem)
                {
                    ClearMouseOverSelection();
                    //
                    _prevMouseOverNodeColors = GetOwnColors(item);
                    //
                    item.BackColor = _mouseOverColor;
                    _prevMouseOverItem = item;
                }
            }
            else ClearMouseOverSelection();
        }
        private void ClearMouseOverSelection()
        {
            if (_prevMouseOverItem != null && _prevMouseOverItem != _prevSelectedItem)
            {
                _prevMouseOverItem.BackColor = _prevMouseOverNodeColors[0];
                _prevMouseOverItem.ForeColor = _prevMouseOverNodeColors[1];
            }
            //
            _prevMouseOverItem = null;
            _prevMouseOverNodeColors = null;
        }
        private void ClearPrevSelection()
        {
            if (_prevSelectedItem != null)
            {
                _prevSelectedItem.BackColor = _prevSelectedItemsColors[0];
                _prevSelectedItem.ForeColor = _prevSelectedItemsColors[1];
            }
            //
            _prevSelectedItem = null;
            _prevSelectedItemsColors = null;
        }
    }
}
