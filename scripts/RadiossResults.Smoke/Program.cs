using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CaeGlobals;
using CaeResults;
using PrePoMax;

static class ResultsSmoke
{
    [STAThread]
    static int Main(string[] args)
    {
        var path = Path.GetFullPath(args[0]);
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        SettingsContainer.IsSaveDisabled = true;
        SettingsContainer.OverrideFileName = Path.GetFullPath("test-settings.json");
        File.WriteAllText(SettingsContainer.OverrideFileName, "{}");
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        Application.EnableVisualStyles();
        var options = new CommandLineOptions { ShowGui="No", Overwrite="No", Rpc="Off", ExitAfterRegeneration="Yes",
            NoSettingsSave=true, OnPrompt="Fail", WorkDirectory=AppContext.BaseDirectory };
        using var form = new FrmMain(options);
        var watch = Stopwatch.StartNew();
        void Until(Func<bool> condition)
        {
            while (!condition())
            {
                Application.DoEvents();
                Thread.Sleep(15);
                if (watch.Elapsed.TotalSeconds > 75) throw new TimeoutException("Results UI");
            }
        }
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        object Member(string name) => typeof(FrmMain).GetField(name,flags).GetValue(form);
        try
        {
            form.Show();
            Until(() => (bool)Member("_startupCompleted"));
            Console.WriteLine("Main initialized");
            var controller = form.Controller;

            typeof(FrmMain).GetMethod("ShowRadiossAnimation",flags).Invoke(form,
                new object[]{Path.GetDirectoryName(path),Path.GetFileName(path)[..^4],null});
            Until(() => !form.IsStateOpening() && controller.CurrentResult?.Radioss != null);
            var result = controller.CurrentResult;
            if (result.UnitSystem.UnitSystemType != UnitSystemType.MM_TON_S_C) throw new Exception("Starter units");
            Console.WriteLine($"{controller.CurrentView} {controller.CurrentFieldData.Name} scale={controller.GetScale()}");
            if (controller.CurrentFieldData.Name != "PLASTIC_STRAIN" || controller.GetScale()!=1 || controller.CurrentView.ToString()!="Results")
                throw new Exception("Wrong initial field or scale");
            var vtk = (vtkControl.vtkControl)Member("_vtk");
            form.ClientSize = new System.Drawing.Size(1560,980);
            form.SetStandardView("Isometric",false);
            form.SetZoomToFit(false);
            form.ArrangeVisibleArrowWidgets();
            vtk.RenderToPNG(args[1]);
            var animation = Member("_frmAnimation");
            animation.GetType().GetMethod("PrepareForm").Invoke(animation, new object[]{form,controller});
            form.SetAnimationFrame(0,false);
            Console.WriteLine("Frame " + controller.CurrentFieldData.StepIncrementId);
            if(controller.CurrentFieldData.StepIncrementId != 1) throw new Exception("First frame");
            form.SetAnimationFrame(result.Radioss.Count-1,false);
            if(controller.CurrentFieldData.StepIncrementId != result.Radioss.Count) throw new Exception("Last frame");
            Console.WriteLine("Playback passed");
            ((Form)animation).Show();
            ((Form)animation).Hide();
            form.SelectFieldOutputComponent("DISP","ALL");
            form.SetFieldData("DISP","ALL");
            ((ToolStripComboBox)Member("tscbStepAndIncrement")).SelectedItem = "1, 2";
            if (controller.CurrentFieldData.Name != "DISP" || controller.CurrentFieldData.StepIncrementId != 2)
                throw new Exception($"Field change {controller.CurrentFieldData.Name} {controller.CurrentFieldData.StepIncrementId}");
            form.SelectFieldOutputComponent("PLASTIC_STRAIN","PEEQ");
            form.SetFieldData("PLASTIC_STRAIN","PEEQ");
            ((ToolStripComboBox)Member("tscbStepAndIncrement")).SelectedItem = "1, "+result.Radioss.Count;
            var part = result.Mesh.Parts.Values.First(p => p.Visible);
            var volume = controller.GetVolumeGridData(part.Name,-1);
            if (volume.Cells.Ids.Length != result.Radioss.Frame(result.Radioss.Count).States.Count(v => v == 1))
                throw new Exception("Deleted elements in volume grid");
            controller.CreateSectionView(result.Mesh.BoundingBox.GetCenter(),new double[]{1,0,0},false,System.Drawing.Color.Empty,false,false);
            controller.RemoveSectionView();
            Console.WriteLine("Field switch and section passed");
            var settings = controller.Settings;
            settings.General.SaveResultsInPmx = true;
            form.Controller.Settings = settings;
            string saved = Path.Combine(AppContext.BaseDirectory, "integration-"+Guid.NewGuid().ToString("N")+".pmxor");
            try
            {
                controller.SaveToPmx(saved);
                controller.Open(saved);
                if (controller.CurrentResult?.Radioss?.Count != result.Radioss.Count ||
                    !controller.CurrentResult.Radioss.IsEmbedded ||
                    controller.CurrentResult.Radioss.Frame(1).Surfaces[0].Length != result.Radioss.Frame(1).Surfaces[0].Length ||
                    !controller.CurrentResult.GetHistory().Sets.ContainsKey("OpenRadioss"))
                    throw new Exception("Reload");
                controller.DrawResults(false);
                Console.WriteLine("Project round trip passed");
            }
            finally { if(File.Exists(saved)) File.Delete(saved); }
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}