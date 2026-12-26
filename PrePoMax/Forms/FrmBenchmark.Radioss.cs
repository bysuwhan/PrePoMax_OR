using CaeGlobals;
using CaeJob;
using CaeModel;
using FileInOut.Output;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using static CaeGlobals.UiText;

namespace PrePoMax
{
    internal sealed class FrmBenchmark : Form
    {
        private readonly Controller controller;
        private readonly ComboBox jobs = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210 };
        private readonly TextBox counts = new() { Dock = DockStyle.Fill };
        private readonly int physical = RadiossParallel.PhysicalCores();
        private readonly int logical = Environment.ProcessorCount;
        private readonly Label description = new() { Dock = DockStyle.Fill };
        private readonly Button defaults = new() { Text = Get("Default combinations"), AutoSize = true };
        private bool MpiAvailable => RadiossParallel.FindMpi() != null && File.Exists(Job.Starter) &&
            File.Exists(AnalysisJob.RadiossEnginePath(Job.Starter, true));
        private readonly Button apply = new() { Text = Get("Apply"), AutoSize = true, Enabled = false };
        private readonly Button run = new() { Text = Get("Run"), AutoSize = true };
        private readonly Button stop = new() { Text = Get("Cancel"), AutoSize = true, Enabled = false };
        private readonly Label status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly DataGridView table = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = SystemColors.Window, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false
        };
        private CancellationTokenSource cancellation;
        private BenchmarkJob Job => (BenchmarkJob)jobs.SelectedItem;

        internal FrmBenchmark(Controller controller)
        {
            this.controller = controller;
            Text = Get("Benchmark") + " · OpenRadioss";
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Font;
            MinimizeBox = false;
            ClientSize = new Size(965, 610);
            MinimumSize = new Size(830, 510);
            ShowInTaskbar = false;
            var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 6 };
            foreach (var size in new[] { 44, 65, 36, 0, 38, 42 })
                panel.RowStyles.Add(size == 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.Absolute, size));
            Controls.Add(panel);
            var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            Label Title(string text) => new() { Text = Get(text), AutoSize = true, Margin = new Padding(5, 7, 7, 0) };
            options.Controls.AddRange([Title("Analysis"), jobs, Title($"{Get("Physical cores")}: {(physical > 0 ? physical.ToString() : "—")}     " +
                $"{Get("Logical processors")}: {logical}"), defaults]);
            defaults.Click += (_, _) => SetDefaults();
            panel.Controls.Add(options, 0, 0);
            panel.Controls.Add(description, 0, 1);
            panel.Controls.Add(counts, 0, 2);
            foreach (string title in new[] { "Parallel mode", "Processes × threads", "Total threads", "Cycles",
                                             "Cycles/s", "Speedup", "Mean increment (s)", "Estimated runtime" })
                table.Columns.Add(title, Get(title));
            table.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            panel.Controls.Add(table, 0, 3);
            panel.Controls.Add(status, 0, 4);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.AddRange([stop, apply, run]);
            panel.Controls.Add(buttons, 0, 5);
            table.SelectionChanged += (_, _) => UpdateApplyButton();
            apply.Click += ApplySelected;
            jobs.DisplayMember = nameof(BenchmarkJob.Name);
            jobs.Items.AddRange(BenchmarkJob.Choices(controller));
            jobs.SelectedIndexChanged += (_, _) => LoadJob();
            jobs.SelectedIndex = 0;
            run.Click += Run;
            stop.Click += (_, _) => cancellation?.Cancel();
            FormClosing += (_, e) => { if (cancellation != null) { cancellation.Cancel(); e.Cancel = true; } };
        }

        private DynamicStep CurrentStep()
        {
            var active = controller.Model?.StepCollection.StepsList.Where(s => s.Active).ToArray();
            if (active is not [DynamicStep { OpenRadioss: true, HasStepTimeControl: true } step])
                throw new CaeException(Get("Use an OpenRadioss dynamic step."));
            return step;
        }

        private void SetDefaults()
        {
            Text = Get("Benchmark") + " · OpenRadioss · " + (AnalysisJob.IsSinglePrecisionStarter(Job.Starter) ? "SP" : "DP");
            bool mpi = MpiAvailable;
            counts.Text = RadiossParallel.Defaults(physical, logical, mpi);
            description.Text = Get("Separate combinations with commas. A single number means SMP threads. For MPI enter processes × 1.") +
                Environment.NewLine + (mpi ? Get("Examples: 6 (SMP), 6×1 (MPI). Speedup is relative to the first row.") :
                Get("Only SMP is available. Check the Intel MPI runtime and matching MPI Engine."));
        }

        private void LoadJob()
        {
            table.Rows.Clear();
            SetDefaults();
            try
            {
                var step = CurrentStep();
                var path = Job.CacheFile(controller.Model);
                var timing = RadiossTiming.Load(path);
                var plan = controller.Settings.Solver.RadiossPlan;
                status.Text = $"{Get("Current analysis")}: {plan.Mode} {plan}";
                if (timing == null) return;
                ShowResults(step, timing);
                var best = timing.Samples.MinBy(row => timing.Estimate(step, row)).Plan;
                status.Text += $"     {Get("Shortest estimated runtime")}: {best.Mode} {best}     {File.GetLastWriteTime(path):g}";
            }
            catch (Exception ex) { status.Text = ex.Message; }
        }

        private void ShowResults(DynamicStep step, RadiossTiming timing)
        {
            table.Rows.Clear();
            double baseline = timing.Samples[0].SecondsPerCycle;
            var fastest = timing.Samples.MinBy(row => timing.Estimate(step, row));
            foreach (var row in timing.Samples)
            {
                int index = table.Rows.Add(row.Plan.Mode, row.Plan.ToString(), row.Processes * row.Threads,
                    row.Cycles, (1 / row.SecondsPerCycle).ToString("N1"),
                    (baseline / row.SecondsPerCycle).ToString("N2") + "×", row.Increment.ToString("E3"),
                    RadiossTiming.Duration(timing.Estimate(step, row)));
                table.Rows[index].Tag = row;
                if (row == fastest)
                {
                    table.CurrentCell = table.Rows[index].Cells[0];
                    table.Rows[index].Selected = true;
                }
            }
            UpdateApplyButton();
        }

        private RadiossSample SelectedSample => table.SelectedRows.Count == 1
            ? table.SelectedRows[0].Tag as RadiossSample : null;

        private void UpdateApplyButton()
        {
            var row = SelectedSample;
            apply.Enabled = cancellation == null && row != null &&
                (row.Processes == 1 || row.Threads == 1 && MpiAvailable) &&
                Math.Max(row.Processes, row.Threads) <= logical;
        }

        private void ApplySelected(object sender, EventArgs e)
        {
            if (!apply.Enabled || SelectedSample is not RadiossSample row) return;
            try
            {
                var settings = controller.Settings;
                settings.Solver.SetRadiossPlan(row.Plan);
                controller.Settings = settings;
                var applied = controller.Settings.Solver.RadiossPlan;
                if (applied != row.Plan) throw new CaeException(Get("Could not apply the selected combination."));
                status.Text = $"{Get("Applied to OpenRadioss settings")}: {applied.Mode} {applied}";
            }
            catch (Exception ex) { ExceptionTools.Show(this, ex); }
        }

        private async void Run(object sender, EventArgs e)
        {
            if (cancellation != null) return;
            using var source = new CancellationTokenSource();
            cancellation = source;
            UpdateApplyButton();
            run.Enabled = defaults.Enabled = counts.Enabled = jobs.Enabled = false;
            stop.Enabled = true;
            string directory = null;
            try
            {
                var job = Job;
                var step = CurrentStep();
                var plans = RadiossParallel.Parse(counts.Text, logical);
                if (plans.Any(plan => plan.Processes > 1) && !MpiAvailable)
                    throw new CaeException(Get("Only SMP is available. Check the Intel MPI runtime and matching MPI Engine."));
                var model = controller.Model;
                status.Text = Get("Preparing benchmark…");
                table.Rows.Clear();
                await Task.Yield();
                var path = job.CacheFile(model);
                directory = Directory.CreateTempSubdirectory("PrePoMaxBench-").FullName;
                RadiossFileWriter.Write(Path.Combine(directory, "Bench"), model, job.Options);
                var runner = new RadiossBenchmark(job.Starter, directory);
                var rows = new List<RadiossSample>();
                int cycles = Math.Clamp(12000000 / model.Mesh.Elements.Count, 60, 800);
                RadiossTiming timing = null;
                foreach (var plan in plans)
                {
                    status.Text = $"{plan.Mode} {plan}    ({rows.Count + 1}/{plans.Length})";
                    var sample = await Task.Run(() => runner.MeasurePlan(plan, step.TimePeriod, step.StepFactor,
                        step.TargetStep, source.Token, cycles), source.Token);
                    source.Token.ThrowIfCancellationRequested();
                    rows.Add(sample);
                    timing = new RadiossTiming(runner.StableIncrement, step.StepFactor, step.TargetStep, rows.ToArray());
                    ShowResults(step, timing);
                    if (rows.Count == plans.Length) timing.Save(path);
                }
                var best = rows.MinBy(row => timing.Estimate(step, row)).Plan;
                status.Text = $"{Get("Shortest estimated runtime")}: {best.Mode} {best}   ·   " +
                              Get("The analysis settings have not changed.");
            }
            catch (OperationCanceledException) { status.Text = Get("Benchmark canceled."); }
            catch (Exception ex)
            {
                status.Text = Get("Benchmark failed.");
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                cancellation = null;
                UpdateApplyButton();
                run.Enabled = defaults.Enabled = counts.Enabled = jobs.Enabled = true;
                stop.Enabled = false;
                if (directory != null)
                {
                    try { Directory.Delete(directory, true); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text += "  " + directory; }
                }
            }
        }
    }
}
