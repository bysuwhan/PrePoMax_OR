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
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CaeMesh;
using CaeGlobals;
using System.ComponentModel;
using System.IO.Compression;
using System.IO;
using static CaeGlobals.Geometry2;

namespace CaeResults
{
    [PmxType(5037)]
    public partial class HistoryResultEntries : NamedClass
    {
        // Variables                                                                                                                
        [PmxKey(0)] private List<double> _time;
        [PmxKey(1)] private List<double> _values;
        [PmxKey(2)] private List<int> _count;
        [PmxKey(3)] private bool _local;
        [PmxKey(4)] private string _unit;
        // Incomplete or mixed sweeps retain solver positions. Positive IDs index the steady-state
        // samples and negative IDs order any other increments independently.
        [PmxKey(5)] private int[] _solverSampleIds;
        private const int SolverSamplesTag = 0x31504D53; // SMP1


        // Properties                                                                                                               
        public List<double> Time { get { return _time; } set { _time = value; } }
        public List<double> Values { get { return _values; } set { _values = value; } }
        public List<int> Count { get { return _count; } set { _count = value; } }
        public bool Local { get { return _local; } set { _local = value; } }
        public string Unit { get { return _unit; } set { _unit = value; } }
        internal int[] SolverSampleIds { get { return _solverSampleIds; } set { _solverSampleIds = value; } }


        // Constructor                                                                                                              
        public HistoryResultEntries(string name, bool local)
            : base()
        {
            _checkName = false;
            _name = name;
            _time = new List<double>();
            _values = new List<double>();
            _count = new List<int>();
            _local = local;
            _unit = null;
        }


        // Static methods                                                                                                           
        public static void WriteToBinaryWriter(HistoryResultEntries historyResultEntries, BinaryWriter bw)
        {
            if (historyResultEntries == null)
            {
                bw.Write((int)0);
            }
            else
            {
                bw.Write((int)1);
                // Name
                bw.Write(historyResultEntries.Name);
                // Time
                if (historyResultEntries.Time == null) bw.Write((int)0);
                else
                {
                    bw.Write((int)1);
                    bw.Write((int)historyResultEntries.Time.Count);
                    foreach (var time in historyResultEntries.Time) bw.Write(time);
                }
                // Values
                if (historyResultEntries.Values == null) bw.Write((int)0);
                else
                {
                    bw.Write((int)1);
                    bw.Write((int)historyResultEntries.Values.Count);
                    foreach (var value in historyResultEntries.Values) bw.Write(value);
                }
                // Count
                if (historyResultEntries.Count == null) bw.Write((int)0);
                else
                {
                    bw.Write((int)1);
                    bw.Write((int)historyResultEntries.Count.Count);
                    foreach (var count in historyResultEntries.Count) bw.Write(count);
                }
                // Local
                bw.Write(historyResultEntries.Local);
                // Unit
                if (historyResultEntries.Unit == null) bw.Write("@null#");
                else bw.Write(historyResultEntries.Unit);
            }
        }
        public static void WriteToFileStream(HistoryResultEntries historyResultEntries, Stream fileStream,
                                             CompressionLevel compressionLevel,
                                             bool compressBlocks = true)
        {
            if (historyResultEntries == null)
            {
                Tools.WriteIntToFileStream(fileStream, 0);
            }
            //
            else
            {
                Tools.WriteIntToFileStream(fileStream, 1);
                //
                using (BinaryWriter bw = new BinaryWriter(new MemoryStream()))
                {
                    WriteToBinaryWriter(historyResultEntries, bw);
                    // The result stream frames each entry separately. Older readers stop after the unit.
                    if (historyResultEntries._solverSampleIds != null)
                    {
                        bw.Write(SolverSamplesTag);
                        foreach (int id in historyResultEntries._solverSampleIds) bw.Write(id);
                    }
                    // Rewind the writer
                    bw.Flush();
                    bw.BaseStream.Position = 0;
                    // Compress the writer
                    byte[] compressedData = compressBlocks ? Tools.Compress(bw.BaseStream, compressionLevel) :
                                                            ((MemoryStream)bw.BaseStream).ToArray();
                    // Write the length of the compressed data
                    Tools.WriteIntToFileStream(fileStream, compressedData.Length);
                    // Write the compressed data
                    fileStream.Write(compressedData, 0, compressedData.Length);
                }
            }
            
        }
        public static HistoryResultEntries ReadFromBinaryReader(BinaryReader br, int version)
        {
            int numItems;
            HistoryResultEntries historyResultEntries;
            //
            int exists = br.ReadInt32();
            if (exists == 1)
            {
                // Name
                string name = br.ReadString();
                historyResultEntries = new HistoryResultEntries(name, false);
                // Time
                exists = br.ReadInt32();
                if (exists == 1)
                {
                    numItems = br.ReadInt32();
                    for (int i = 0; i < numItems; i++) historyResultEntries.Time.Add(br.ReadDouble());
                }
                // Values
                exists = br.ReadInt32();
                if (exists == 1)
                {
                    numItems = br.ReadInt32();
                    for (int i = 0; i < numItems; i++) historyResultEntries.Values.Add(br.ReadDouble());
                }
                // Count
                exists = br.ReadInt32();
                if (exists == 1)
                {
                    numItems = br.ReadInt32();
                    for (int i = 0; i < numItems; i++) historyResultEntries.Count.Add(br.ReadInt32());
                }
                // Local
                historyResultEntries.Local = br.ReadBoolean();
                // Unit
                historyResultEntries.Unit = br.ReadString();
                if (historyResultEntries.Unit == "@null#") historyResultEntries.Unit = null;
                //
                return historyResultEntries;
            }
            return null;
        }
        public static HistoryResultEntries ReadFromFileStream(Stream fileStream, int version, bool blocksCompressed = true)
        {
            int exists = Tools.ReadIntFromFileStream(fileStream);
            //
            if (exists == 1)
            {
                int numOfBytes = Tools.ReadIntFromFileStream(fileStream);
                byte[] compressedData = new byte[numOfBytes];
                fileStream.Read(compressedData, 0, compressedData.Length);
                //
                HistoryResultEntries historyResultEntries;
                using (MemoryStream memoryStream = new MemoryStream(compressedData))
                using (BinaryReader br = new BinaryReader(blocksCompressed ? Tools.Decompress(memoryStream) : memoryStream))
                {
                    historyResultEntries = ReadFromBinaryReader(br, version);
                    if (br.BaseStream.Length - br.BaseStream.Position >= sizeof(int) && br.ReadInt32() == SolverSamplesTag)
                    {
                        int count = historyResultEntries.Values.Count;
                        if (br.BaseStream.Length - br.BaseStream.Position < (long)count * sizeof(int))
                            throw new InvalidDataException("Incomplete history sample identifiers.");
                        int[] ids = new int[count];
                        int sweep = 0;
                        int other = int.MinValue;
                        for (int i = 0; i < count; i++)
                        {
                            int id = br.ReadInt32();
                            if (id == 0 || id <= (id > 0 ? sweep : other))
                                throw new InvalidDataException("Invalid history sample order.");
                            if (id > 0) sweep = id;
                            else other = id;
                            ids[i] = id;
                        }
                        historyResultEntries._solverSampleIds = ids;
                    }
                }
                return historyResultEntries;
            }
            else return null;
        }


        // Methods                                                                                                                  
        public void Add(double time, double value)
        {
            _time.Add(time);
            _values.Add(value);
            _count.Add(1);
        }
        internal void EnsureAdditionalCapacity(int count)
        {
            _time.EnsureCapacity(_time.Count + count);
            _values.EnsureCapacity(_values.Count + count);
            _count.EnsureCapacity(_count.Count + count);
        }
        internal void AddHarmonicCycle(float[] values)
        {
            EnsureAdditionalCapacity(values.Length);
            for (int angle = 0; angle < values.Length; angle++) Add(angle, values[angle]);
        }
        internal void RemoveLastCycle(int length)
        {
            _time.RemoveRange(_time.Count - length, length);
            _values.RemoveRange(_values.Count - length, length);
            _count.RemoveRange(_count.Count - length, length);
        }
        internal int GetSolverSampleId(int row)
        {
            return _solverSampleIds == null ? row + 1 : _solverSampleIds[row];
        }
        internal void KeepSolverSample(int id)
        {
            int row = _solverSampleIds == null ? id - 1 : Array.IndexOf(_solverSampleIds, id);
            if (row < 0 || row >= _values.Count)
            {
                _time = new List<double>();
                _values = new List<double>();
                _count = new List<int>();
                _solverSampleIds = Array.Empty<int>();
                return;
            }
            _time = new List<double> { _time[row] };
            _values = new List<double> { _values[row] };
            _count = new List<int> { row < _count.Count ? _count[row] : 1 };
            _solverSampleIds = new int[] { id };
        }
        // An FRD field time is stored as a float, while the DAT participation header gives a double.
        // Compare at field precision only at corresponding positions when one series uses field times.
        internal static bool SameSampleTime(double a, double b, bool allowFieldPrecision)
        {
            if (a == b) return true;
            if (!allowFieldPrecision || a == 0 || b == 0 || !double.IsFinite(a) || !double.IsFinite(b)) return false;
            return (float)a == b || a == (float)b;
        }
        internal static bool CompareSelectedSteps(int? step, int? otherStep)
        {
            // When the user explicitly chose two different steps, compare their curves by frequency.
            return step > 0 && otherStep > 0 && step != otherStep;
        }
        internal bool HasSameSamples(HistoryResultEntries other, int? fieldStep = null, int? otherFieldStep = null)
        {
            if (!_time.SequenceEqual(other.Time))
            {
                bool allowFieldPrecision = fieldStep.HasValue != otherFieldStep.HasValue;
                if (!allowFieldPrecision || _time.Count != other.Time.Count) return false;
                for (int i = 0; i < _time.Count; i++)
                {
                    if (!SameSampleTime(_time[i], other.Time[i], allowFieldPrecision)) return false;
                }
            }
            if (_solverSampleIds == other._solverSampleIds || CompareSelectedSteps(fieldStep, otherFieldStep)) return true;
            for (int i = 0; i < _time.Count; i++)
            {
                if (GetSolverSampleId(i) != other.GetSolverSampleId(i)) return false;
            }
            return true;
        }
        // A frequency can occur in more than one sweep. Only align a shorter series if the surrounding
        // samples uniquely locate it. Otherwise two different sweeps could be paired at the same frequency.
        internal bool TryGetSampleRows(List<double> times, out int[] rows)
        {
            rows = null;
            if (_time.Count == times.Count) return _time.SequenceEqual(times);
            if (_time.Count > times.Count) return false;
            int[] indices = new int[_time.Count];
            int row = 0;
            for (int i = 0; i < _time.Count; i++)
            {
                while (row < times.Count && !times[row].Equals(_time[i])) row++;
                if (row == times.Count) return false;
                indices[i] = row++;
            }
            // Matching from the end must give the same rows.
            row = times.Count - 1;
            for (int i = _time.Count - 1; i >= 0; i--)
            {
                while (row > indices[i] && !times[row].Equals(_time[i])) row--;
                if (row-- != indices[i]) return false;
            }
            rows = indices;
            return true;
        }
        public void Append(HistoryResultEntries historyResultEntry)
        {
            // Appended result files have independent solver numbering.
            _solverSampleIds = null;
            _time.AddRange(historyResultEntry.Time);
            _values.AddRange(historyResultEntry.Values);
        }
        public void ShiftTime(double timeShift)
        {
            List<double> newTime = new List<double>();
            foreach (var time in _time) newTime.Add(time + timeShift);
            _time = newTime;
        }
        public void SumValue(double value)
        {
            _values[_values.Count - 1] += value;
            _count[_count.Count - 1]++;
        }
        public void ComputeAverage()
        {
            for (int i = 0; i < _values.Count; i++)
            {
                if (_count[i] > 1) _values[i] /= _count[i];
            }
        }
        public void KeepOnly(double[][] minMaxTime)
        {
            double[] time = _time.ToArray();
            double[] values = _values.ToArray();
            int[] count = _count.ToArray();
            List<int> ids = _solverSampleIds == null ? null : new List<int>();
            //
            _time.Clear();
            _values.Clear();
            _count.Clear();
            //
            bool add;
            for (int i = 0; i < time.Length; i++)
            {
                add = false;
                foreach (var pair in minMaxTime)
                {
                    if (pair[0] <= time[i] && time[i] <= pair[1])
                    {
                        add = true;
                        break;
                    }
                }
                //
                if (add)
                {
                    ids?.Add(_solverSampleIds[i]);
                    _time.Add(time[i]);
                    _values.Add(values[i]);
                    //
                    if (i >= count.Length) _count.Add(1); // error handling
                    else _count.Add(count[i]);
                }
            }
            _solverSampleIds = ids?.ToArray();
        }
    }
}
