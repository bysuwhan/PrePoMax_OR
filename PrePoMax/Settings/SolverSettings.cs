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
using System.IO;
using CaeGlobals;
using CaeJob;
using CaeMesh;
using CaeModel;

namespace PrePoMax
{
    [PmxType(10543)]
    public class SolverSettings : ISettings
    {
        // Variables
        [PmxKey(0)] private string _workDirectory;
        [PmxKey(1)] private bool _usePmxFolderAsWorkDirectory;
        [PmxKey(2)] private int _numCPUs;
        [PmxKey(3)] private string _calculixExe;
        [PmxKey(4)] private SolverTypeEnum _calculixDefaultSolverType;
        [PmxKey(5)] private List<EnvironmentVariable> _environmentVariables;
        [PmxKey(6)] private ConvertPyramidsToEnum _convertPyramidsTo;
        [PmxKey(7)] private bool _binaryResultsFile;
        [PmxKey(8)] private string _abaqusExe;
        [PmxKey(9)] private string _femasterExe;
        [PmxKey(10)] private string _radiossExe;
        [PmxKey(11)] private bool _radiossSmp;
        [PmxKey(12)] private int _radiossCount;
        private static readonly Lazy<int> PhysicalCores = new(() =>
            Math.Clamp(RadiossParallel.PhysicalCores(), 1, Environment.ProcessorCount));

        public bool RadiossSmp { get => _radiossSmp; set => _radiossSmp = value; }
        public int RadiossCount
        {
            get => _radiossCount > 0 ? Math.Min(_radiossCount, Environment.ProcessorCount) : PhysicalCores.Value;
            set
            {
                if (value < 1 || value > Environment.ProcessorCount)
                    throw new CaeException(UiText.Get("CPU count") + ": 1 – " + Environment.ProcessorCount);
                _radiossCount = value;
            }
        }
        public RadiossParallel RadiossPlan => RadiossSmp ? new(1, RadiossCount) : new(RadiossCount, 1);

        public void SetRadiossPlan(RadiossParallel plan)
        {
            if (plan.Processes != 1 && plan.Threads != 1) throw new ArgumentException(nameof(plan));
            RadiossCount = plan.Processes == 1 ? plan.Threads : plan.Processes;
            RadiossSmp = plan.Processes == 1;
        }

        public static string NonEnglishDirectoryWarning = "The selected work directory path contains non-English characters. " +
                                                          "Some program features might not work as expected.";


        // Properties
        public string WorkDirectoryForSettingsOnly
        {
            get { return Tools.GetGlobalPath(_workDirectory); }
            set
            {
                string path = Tools.GetGlobalPath(value);
                _workDirectory = Tools.GetLocalPath(path);
            }
        }
        public bool UsePmxFolderAsWorkDirectory
        {
            get { return _usePmxFolderAsWorkDirectory; }
            set { _usePmxFolderAsWorkDirectory = value; }
        }
        public int NumCPUs
        {
            get { return _numCPUs; }
            set { _numCPUs = Math.Max(1, value); }
        }
        public string CalculixExe
        {
            get { return Tools.GetGlobalPath(_calculixExe); }
            set { _calculixExe = SetExecutable(value, "CalculiX"); }
        }
        public SolverTypeEnum CalculixDefaultSolverType
        {
            get { return _calculixDefaultSolverType; }
            set { _calculixDefaultSolverType = value; }
        }
        public List<EnvironmentVariable> EnvironmentVariables
        {
            get { return _environmentVariables; }
            set { _environmentVariables = value; }
        }
        public ConvertPyramidsToEnum ConvertPyramidsTo
        {
            get { return _convertPyramidsTo; }
            set { _convertPyramidsTo = value; }
        }
        public bool BinaryResultsFile
        {
            get { return _binaryResultsFile; }
            set { _binaryResultsFile = value; }
        }
        public string AbaqusExe
        {
            get { return Tools.GetGlobalPath(_abaqusExe); }
            set { _abaqusExe = SetExecutable(value, "Abaqus"); }
        }
        public string RadiossExe
        {
            get
            {
                if (_radiossExe != null) return Tools.GetGlobalPath(_radiossExe);
                string root = Environment.GetEnvironmentVariable("OPENRADIOSS_PATH");
                if (!string.IsNullOrEmpty(root)) return Path.Combine(root, "exec", "starter_win64.exe");
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed) continue;
                    var path = Path.Combine(drive.Name, "OpenRadioss", "exec", "starter_win64.exe");
                    if (File.Exists(path)) return path;
                }
                return null;
            }
            set { _radiossExe = SetExecutable(value, "OpenRadioss"); }
        }

        public string FEMasterExe
        {
            get { return Tools.GetGlobalPath(_femasterExe); }
            set { _femasterExe = SetExecutable(value, "FEMaster"); }
        }


        // Constructors
        public SolverSettings()
        {
            Reset();
        }


        // Methods
        public void CheckValues()
        {
        }
        public void Reset()
        {
            _workDirectory = null;
            _usePmxFolderAsWorkDirectory = false;
            _numCPUs = 1;
            _calculixExe = null;
            _calculixDefaultSolverType = SolverTypeEnum.Pardiso;
            _environmentVariables = null;
            _convertPyramidsTo = ConvertPyramidsToEnum.Wedges;
            _binaryResultsFile = false;
            _abaqusExe = null;
            _femasterExe = null;
            _radiossExe = null;
            _radiossSmp = false;
            _radiossCount = 0;
        }
        private static string SetExecutable(string value, string solverName)
        {
            string path = Tools.GetGlobalPath(value);
            if (!File.Exists(path))
                throw new Exception("The selected " + solverName + " executable does not exist.");
            string extension = Path.GetExtension(path);
            if (extension != ".exe" && extension != ".bat" && extension != ".cmd")
                throw new Exception("The selected executable's file extension is not .exe, .bat or .cmd.");
            return Tools.GetLocalPath(path);
        }
    }
}
