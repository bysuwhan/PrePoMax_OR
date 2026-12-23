using CaeGlobals;
using System.Windows.Forms;

namespace UserControls
{
    public static class UiTranslation
    {
        public static void Apply(Control control)
        {
            if (!UiText.Enabled) return;
            if (control.ContextMenuStrip != null) ApplyItems(control.ContextMenuStrip.Items);
            // Skip editable controls, property values, and lists whose text is a model identifier.
            if (control is PropertyGrid || control is TextBoxBase || control is ComboBox) return;
            if (control is Form or ButtonBase or GroupBox or TabPage or Label)
                control.Text = UiText.Get(control.Text);
            if (control is ToolStrip strip) ApplyItems(strip.Items);
            if (control is ListView list)
                foreach (ColumnHeader column in list.Columns) column.Text = UiText.Get(column.Text);
            if (control is DataGridView grid)
            {
                foreach (DataGridViewColumn column in grid.Columns)
                    column.HeaderText = UiText.Get(column.HeaderText);
                return;
            }
            foreach (Control child in control.Controls) Apply(child);
        }

        private static void ApplyItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem item in items)
            {
                if (item is ToolStripMenuItem or ToolStripButton or ToolStripDropDownButton or ToolStripLabel)
                    item.Text = UiText.Get(item.Text);
                item.ToolTipText = UiText.Get(item.ToolTipText);
                if (item is ToolStripDropDownItem menu && menu.HasDropDownItems)
                    ApplyItems(menu.DropDownItems);
            }
        }
    }
}
