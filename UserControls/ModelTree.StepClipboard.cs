using CaeGlobals;
using CaeModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace UserControls
{
    public partial class ModelTree
    {
        private ToolStripMenuItem _copyStepItem;
        private ToolStripMenuItem _pasteStepItem;
        private Func<StepCollection> _currentSteps;
        private WeakReference<StepCollection> _copiedSteps;
        private NamedClass[] _copiedStepItems;

        public void ConfigureStepClipboard(Func<StepCollection> currentSteps, Action<string, NamedClass> addCommand)
        {
            _currentSteps = currentSteps;
            _copyStepItem = new ToolStripMenuItem(UiText.Get("Copy"), null, CopyStepItem);
            _pasteStepItem = new ToolStripMenuItem(UiText.Get("Paste"), null,
                (sender, e) => PasteStepItem(addCommand));
            int index = cmsTree.Items.IndexOf(tsmiDuplicate);
            cmsTree.Items.Insert(index, _copyStepItem);
            cmsTree.Items.Insert(index + 1, _pasteStepItem);
        }

        private string StepItemFolder(object item) => item switch
        {
            HistoryOutput => _modelHistoryOutputsName,
            FieldOutput => _modelFieldOutputsName,
            BoundaryCondition => _boundaryConditionsName,
            CaeModel.Load => _loadsName,
            DefinedField => _definedFieldsName,
            _ => null
        };

        private Step GetClipboardStep(TreeNode node)
        {
            if (node?.TreeView != cltvModel) return null;
            string name = GetStepNameFromNode(node);
            return name == null ? null : _currentSteps()?.GetStep(name);
        }

        private bool CanCopyStepItems(TreeNode[] nodes) =>
            nodes.Length > 0 && nodes.All(n => StepItemFolder(n.Tag) != null && GetClipboardStep(n) != null);

        private bool CanPasteStepItem(TreeNode node, Step step)
        {
            if (step == null || _copiedStepItems == null || !_copiedSteps.TryGetTarget(out var source) ||
                !ReferenceEquals(source, _currentSteps())) return false;
            if (node.Tag is not Step)
            {
                string folder = node.Parent?.Tag is Step ? node.Name : StepItemFolder(node.Tag);
                if (_copiedStepItems.Any(item => StepItemFolder(item) != folder)) return false;
            }
            return _copiedStepItems.All(item => item switch
            {
                HistoryOutput or FieldOutput => true,
                BoundaryCondition bc => step.IsBoundaryConditionSupported(bc),
                CaeModel.Load load => step.IsLoadSupported(load),
                DefinedField field => step.IsDefinedFieldSupported(field),
                _ => false
            });
        }

        private void PrepareStepClipboard(TreeNode[] nodes)
        {
            if (_copyStepItem == null) return;
            TreeNode node = nodes.Length == 1 ? nodes[0] : null;
            Step step = GetClipboardStep(node);
            _copyStepItem.Visible = CanCopyStepItems(nodes);
            _pasteStepItem.Visible = step != null && (node.Tag is Step || node.Parent?.Tag is Step ||
                                                       StepItemFolder(node.Tag) != null);
            _pasteStepItem.Enabled = CanPasteStepItem(node, step);
        }

        private void CopyStepItem(object sender, EventArgs e)
        {
            try
            {
                var nodes = GetSelectedNodesIncludingGroupItems(cltvModel);
                if (!CanCopyStepItems(nodes)) return;
                _copiedStepItems = nodes.Select(n => ((NamedClass)n.Tag).DeepClone()).ToArray();
                _copiedSteps = new WeakReference<StepCollection>(_currentSteps());
            }
            catch (Exception ex) { ExceptionTools.Show(this, ex); }
        }

        private static string StepItemName<T>(CaeGlobals.OrderedDictionary<string, T> items, string name)
        {
            if (!items.ContainsKey(name)) return name;
            var names = new HashSet<string>(items.Keys, items.Comparer);
            return names.GetNextNumberedKey(NamedClass.GetNameWithoutLastValue(name));
        }

        private void PasteStepItem(Action<string, NamedClass> addCommand)
        {
            try
            {
                var node = GetSingleSelectedNodeIncludingGroupItems(cltvModel);
                Step step = GetClipboardStep(node);
                if (!CanPasteStepItem(node, step)) return;
                foreach (var item in _copiedStepItems)
                {
                    var copy = item.DeepClone();
                    copy.Name = copy switch
                    {
                        HistoryOutput => StepItemName(step.HistoryOutputs, copy.Name),
                        FieldOutput => StepItemName(step.FieldOutputs, copy.Name),
                        BoundaryCondition => StepItemName(step.BoundaryConditions, copy.Name),
                        CaeModel.Load => StepItemName(step.Loads, copy.Name),
                        DefinedField => StepItemName(step.DefinedFields, copy.Name),
                        _ => throw new NotSupportedException()
                    };
                    // Let the normal add command rebuild picked regions even when pasting into an earlier step.
                    if (copy is IMultiRegion { CreationData: not null } region) region.RegionType = RegionTypeEnum.Selection;
                    addCommand(step.Name, copy);
                }
            }
            catch (Exception ex) { ExceptionTools.Show(this, ex); }
        }
    }
}
