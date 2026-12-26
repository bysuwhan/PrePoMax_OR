using CaeGlobals;
using CaeModel;
using System;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using UserControls;

static class StepClipboardSmoke
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [STAThread]
    static void Main()
    {
        UiText.Initialize(UiText.Korean, CultureInfo.CurrentCulture);
        using var tree = new ModelTree { DisableSelectionsChanged = true };
        var steps = new StepCollection();
        var source = new StaticStep("Source", false);
        var target = new StaticStep("Target", false);
        var thermal = new HeatTransferStep("Thermal");
        var radioss = DynamicStep.CreateOpenRadioss("Radioss");
        const RegionTypeEnum nodes = RegionTypeEnum.NodeSetName;
        source.AddHistoryOutput(new NodalHistoryOutput("History", NodalHistoryVariable.RF, "Set", nodes));
        source.AddFieldOutput(new NodalFieldOutput("Field", NodalFieldVariable.U));
        var support = new FixedBC("Support", "Set", nodes, false);
        source.AddBoundaryCondition(support);
        source.AddLoad(new CLoad("Force", "Set", nodes, 12, 0, 0, false, false, 0));
        source.AddDefinedField(new DefinedTemperature("Temp", "Set", nodes, 42));
        var picked = new FixedBC("Picked", "Internal", nodes, false)
        {
            CreationIds = new[] { 2, 5 }, CreationData = new Selection()
        };
        target.AddBoundaryCondition(picked);

        NamedClass added = null;
        tree.ConfigureStepClipboard(() => steps, (name, item) =>
        {
            var step = steps.GetStep(name);
            switch (item)
            {
                case HistoryOutput h: step.AddHistoryOutput(h); break;
                case FieldOutput f: step.AddFieldOutput(f); break;
                case BoundaryCondition b: step.AddBoundaryCondition(b); break;
                case Load l: step.AddLoad(l); break;
                case DefinedField d: step.AddDefinedField(d); break;
            }
            added = item;
        });
        T Get<T>(string field) => (T)typeof(ModelTree).GetField(field, Private).GetValue(tree);
        var model = Get<CodersLabTreeView>("cltvModel");
        var copy = Get<ToolStripMenuItem>("_copyStepItem");
        var paste = Get<ToolStripMenuItem>("_pasteStepItem");
        TreeNode Add(Step step)
        {
            steps.AddStep(step, false);
            return (TreeNode)typeof(ModelTree).GetMethod("AddStep", Private).Invoke(tree, new object[] { step });
        }
        var to = Add(target);
        var from = Add(source);
        var heat = Add(thermal);
        var explicitStep = Add(radioss);
        void Select(params TreeNode[] selection)
        {
            model.SelectedNodes.Clear();
            foreach (var node in selection)
                model.SelectedNodes.Add(node ?? throw new Exception("Missing menu target"));
            typeof(ModelTree).GetMethod("PrepareToolStripItem", Private).Invoke(tree, new object[] { model });
        }
        Select(to);
        if (paste.Enabled || copy.Text != "복사" || paste.Text != "붙여넣기") throw new Exception("Empty clipboard");
        foreach (var (folder, name) in new[] { ("History Outputs","History"), ("Field Outputs","Field"),
                 ("BCs","Support"), ("Loads","Force"), ("Defined Fields","Temp") })
        {
            var node = from.Nodes[folder].Nodes[name];
            Select(node);
            if (!copy.Available) throw new Exception(name);
            copy.PerformClick();
            if (name == "Support") support.RegionName = "Edited";
            Select(to.Nodes[folder == "Loads" ? "BCs" : "Loads"]);
            if (paste.Enabled) throw new Exception("Wrong folder accepted");
            Select(to.Nodes[folder]);
            if (!paste.Available || !paste.Enabled) throw new Exception("Paste disabled for " + name);
            paste.PerformClick();
            var first = added;
            if (first == node.Tag || first.Name != name || first.GetType() != node.Tag.GetType())
                throw new Exception("Copy mismatch " + name);
            if (first is IMultiRegion region && region.RegionName != "Set") throw new Exception("Region changed");
            Select(to);
            paste.PerformClick();
            if (added == first || added.Name != name + "-1") throw new Exception("Collision " + name);
            Select(heat);
            if (name is "Support" or "Force" or "Temp" && paste.Enabled) throw new Exception("Thermal " + name);
            Select(explicitStep);
            if (name is "Force" or "Temp" && paste.Enabled) throw new Exception("Radioss " + name);
            Console.WriteLine(folder + " passed");
        }
        Select(to.Nodes["BCs"].Nodes["Picked"]);
        copy.PerformClick();
        picked.CreationIds[0] = 7;
        Select(from.Nodes["BCs"].Nodes["Support"]);
        paste.PerformClick();
        var result = source.BoundaryConditions["Picked"];
        if (result.RegionType != RegionTypeEnum.Selection || result.CreationData == null ||
            result.CreationIds[0] != 2 || result.CreationIds[1] != 5) throw new Exception("Selection lost");
        var bc = from.Nodes["BCs"].Nodes["Support"];
        var other = to.Nodes["BCs"].Nodes["Picked"];
        var force = from.Nodes["Loads"].Nodes["Force"];
        Select(bc, from.Nodes["Loads"]);
        if (copy.Available) throw new Exception("Folder included in copy");
        Select(bc, other);
        if (!copy.Available) throw new Exception("Multiple BCs unavailable");
        copy.PerformClick();
        Select(to.Nodes["BCs"]);
        if (!paste.Enabled) throw new Exception("Multiple BC paste disabled");
        paste.PerformClick();
        if (!target.BoundaryConditions.ContainsKey("Support-2") || !target.BoundaryConditions.ContainsKey("Picked-1"))
            throw new Exception("Multiple BC collision");
        Select(bc, force, from.Nodes["History Outputs"].Nodes["History"],
               from.Nodes["Field Outputs"].Nodes["Field"], from.Nodes["Defined Fields"].Nodes["Temp"]);
        if (!copy.Available) throw new Exception("Mixed copy unavailable");
        copy.PerformClick();
        Select(to.Nodes["BCs"]);
        if (paste.Enabled) throw new Exception("Mixed paste into folder");
        Select(explicitStep);
        if (paste.Enabled) throw new Exception("Partially supported paste");
        Select(to);
        if (!paste.Enabled) throw new Exception("Mixed paste disabled");
        paste.PerformClick();
        if (!target.BoundaryConditions.ContainsKey("Support-3") || !target.Loads.ContainsKey("Force-2") ||
            !target.HistoryOutputs.ContainsKey("History-2") || !target.FieldOutputs.ContainsKey("Field-2") ||
            !target.DefinedFields.ContainsKey("Temp-2")) throw new Exception("Incomplete mixed paste");
        Console.WriteLine("Multiple BCs and mixed selection passed");
        steps = new StepCollection();
        steps.AddStep(target, false);
        Select(to);
        if (paste.Enabled) throw new Exception("Clipboard crossed model boundary");
        Console.WriteLine("Selection snapshot and model isolation passed");
    }
}
