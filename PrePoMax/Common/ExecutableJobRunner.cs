// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using CaeJob;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PrePoMax
{
    internal class ExecutableJobRunner
    {
        // Variables                                                                                                                
        private ExecutableJob _executableJob;
        private Func<TimeSpan> _getTimeLimit;
        private const int MaxConcurrentMeshJobs = 4;
        private volatile CancellationTokenSource _meshBatch;


        // Properties                                                                                                               
        public bool IsRunning
        {
            get { return _meshBatch != null || _executableJob != null && _executableJob.JobStatus == JobStatus.Running; }
        }
        public bool WasKilled { get { return _executableJob != null && _executableJob.JobStatus == JobStatus.Killed; } }
        public bool WasTimedOut { get { return _executableJob != null && _executableJob.JobStatus == JobStatus.TimedOut; } }
        public string ErrorData { get { return _executableJob == null ? null : _executableJob.ErrorData; } }


        // Constructors                                                                                                             
        public ExecutableJobRunner(Func<TimeSpan> getTimeLimit)
        {
            _executableJob = null;
            _getTimeLimit = getTimeLimit;
        }


        // Methods                                                                                                                  
        public JobStatus Run(string name, string executable, string argument, string workDirectory,
                             Action<string> appendOutput)
        {
            return Run(new ExecutableJob(name, executable, argument, workDirectory), appendOutput);
        }
        public JobStatus Run(ExecutableJob job, Action<string> appendOutput)
        {
            _executableJob = job;
            _executableJob.TimeLimit = _getTimeLimit();
            // A job run from the user interface thread holds that thread until the job ends, while the output
            // the job reports from its reading thread is marshalled to the output window on it - which waits
            // for the job forever. That output is held and written by the calling thread instead, in order.
            Action<string> output = appendOutput;
            List<string> heldOutput = null;
            if (appendOutput != null && Application.MessageLoop)
            {
                int callingThreadId = Thread.CurrentThread.ManagedThreadId;
                heldOutput = new List<string>();
                output = data =>
                {
                    if (Thread.CurrentThread.ManagedThreadId != callingThreadId)
                    {
                        lock (heldOutput) heldOutput.Add(data);
                        return;
                    }
                    WriteHeldOutput(heldOutput, appendOutput);
                    appendOutput(data);
                };
            }
            _executableJob.AppendOutput += output;
            try
            {
                _executableJob.Submit();
            }
            finally
            {
                if (heldOutput != null) WriteHeldOutput(heldOutput, appendOutput);
            }
            //
            return _executableJob.JobStatus;
        }
        /// <summary>
        /// Only the external processes run concurrently. Each job has its own files and time limit.
        /// Deliver output in selection order on the calling thread.
        /// </summary>
        public void RunMeshBatch(ExecutableJob[] jobs, Exception[] errors, Action<string> appendOutput)
        {
            int count = jobs.Length;
            TimeSpan timeLimit = _getTimeLimit();
            // The mesher also uses several threads and holds a copy of its mesh.
            int workers = Math.Min(MaxConcurrentMeshJobs, Math.Min(Environment.ProcessorCount, count));
            int next = -1;
            _executableJob = null;
            using (CancellationTokenSource stop = new CancellationTokenSource())
            {
                _meshBatch = stop;
                try
                {
                    // One queue per part keeps the output together, including on the UI thread.
                    BlockingCollection<string>[] outputs = new BlockingCollection<string>[count];
                    for (int i = 0; i < count; i++) outputs[i] = new BlockingCollection<string>();
                    List<Task> tasks = new List<Task>(workers);
                    try
                    {
                        for (int w = 0; w < workers; w++)
                            tasks.Add(Task.Factory.StartNew(RunJobs, CancellationToken.None, TaskCreationOptions.LongRunning,
                                                            TaskScheduler.Default));
                        foreach (BlockingCollection<string> output in outputs)
                        {
                            foreach (string data in output.GetConsumingEnumerable()) appendOutput(data);
                        }
                    }
                    finally
                    {
                        Task.WaitAll(tasks.ToArray());
                        foreach (BlockingCollection<string> output in outputs) output.Dispose();
                    }
                    //
                    void RunJobs()
                    {
                        int index;
                        while ((index = Interlocked.Increment(ref next)) < count)
                        {
                            ExecutableJob job = jobs[index];
                            BlockingCollection<string> output = outputs[index];
                            try
                            {
                                if (job == null || stop.IsCancellationRequested) continue;
                                job.AllowConcurrentRuns = true;
                                job.TimeLimit = timeLimit;
                                job.AppendOutput += output.Add;
                                job.Submit(stop.Token);
                            }
                            catch (Exception ex) { errors[index] = ex; }
                            finally { output.CompleteAdding(); }
                        }
                    }
                }
                finally { _meshBatch = null; }
            }
        }
        public void RunConcurrently(string name, string executable, string[] arguments, string workDirectory,
                                    Action<string> appendOutput, Action<int, JobStatus> jobEnded)
        {
            // A job names its output files after itself, so the jobs that run at the same time take the names of
            // the slots they run in. The output of a job is written as a whole once the job has ended and jobEnded
            // has returned, followed by how many jobs have ended. Called from the user interface thread, which is
            // held until all jobs end, the output is held for the same reason Run holds it and written by that
            // thread at the end, in the order of the arguments
            int numOfSlots = Math.Max(1, Math.Min(Environment.ProcessorCount, arguments.Length));
            ConcurrentQueue<int> freeSlots = new ConcurrentQueue<int>();
            for (int i = 1; i <= numOfSlots; i++) freeSlots.Enqueue(i);
            bool holdOutput = Application.MessageLoop;
            StringBuilder[] outputs = new StringBuilder[arguments.Length];
            object writeLock = new object();
            int numOfEndedJobs = 0;
            TimeSpan timeLimit = _getTimeLimit();
            ParallelOptions options = new ParallelOptions();
            options.MaxDegreeOfParallelism = numOfSlots;
            //
            Parallel.For(0, arguments.Length, options, index =>
            {
                int slot;
                freeSlots.TryDequeue(out slot);
                StringBuilder output = new StringBuilder();
                outputs[index] = output;
                ExecutableJob job = new ExecutableJob(name + "-" + slot, executable, arguments[index], workDirectory);
                job.AllowConcurrentRuns = true;
                job.TimeLimit = timeLimit;
                job.AppendOutput += data => { lock (output) output.Append(data); };
                JobStatus jobStatus;
                try
                {
                    job.Submit();
                    jobStatus = job.JobStatus;
                }
                catch (Exception ex)
                {
                    lock (output) output.AppendLine(ex.Message);
                    jobStatus = JobStatus.Failed;
                }
                finally
                {
                    freeSlots.Enqueue(slot);
                }
                jobEnded(index, jobStatus);
                //
                if (appendOutput != null && !holdOutput)
                {
                    string jobOutput;
                    lock (output) jobOutput = output.ToString();
                    lock (writeLock)
                    {
                        numOfEndedJobs++;
                        appendOutput(jobOutput + name + " job " + numOfEndedJobs + " of " + arguments.Length + " ended." +
                                     Environment.NewLine);
                    }
                }
            });
            //
            if (appendOutput != null && holdOutput)
            {
                foreach (StringBuilder output in outputs) appendOutput(output.ToString());
            }
        }
        private static void WriteHeldOutput(List<string> heldOutput, Action<string> appendOutput)
        {
            string[] data;
            lock (heldOutput)
            {
                data = heldOutput.ToArray();
                heldOutput.Clear();
            }
            foreach (string item in data) appendOutput(item);
        }
        public void ClearLastJob()
        {
            if (!IsRunning) _executableJob = null;
        }
        public bool Kill(string message)
        {
            CancellationTokenSource batch = _meshBatch;
            if (batch != null)
            {
                try { batch.Cancel(); }
                catch (ObjectDisposedException) { return false; }
                return true;
            }
            if (!IsRunning) return false;
            //
            _executableJob.Kill(message);
            return true;
        }
    }
}
