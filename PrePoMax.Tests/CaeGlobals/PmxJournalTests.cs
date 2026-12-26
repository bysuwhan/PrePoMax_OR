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
using Xunit;

namespace PrePoMax.Tests
{
    public sealed class PmxJournalTests : IDisposable
    {
        // Variables                                                                                                                
        private readonly TemporaryFolder _folder;
        private readonly string _fileName;


        // Constructors                                                                                                             
        public PmxJournalTests()
        {
            _folder = new TemporaryFolder();
            _fileName = _folder.GetFileName("history.pmh");
        }


        // Methods                                                                                                                  
        public void Dispose()
        {
            _folder.Dispose();
        }
        [Fact]
        public void Write_AddedItem_KeepsTheBytesBefore()
        {
            PmxJournal journal = new PmxJournal(_fileName);
            List<object> items = new List<object> { "first", new double[] { 1, 2.5 } };
            journal.Write(items);
            byte[] before = File.ReadAllBytes(_fileName);
            items.Add("third");
            journal.Write(items);
            byte[] after = File.ReadAllBytes(_fileName);
            //
            Assert.True(PmxJournal.IsJournal(_fileName));
            Assert.Equal(before, after.AsSpan(0, before.Length).ToArray());
            Assert.Equal(items, ReadComplete());
        }
        [Fact]
        public void Write_RemovedOrReplacedItems_AreGone()
        {
            PmxJournal journal = new PmxJournal(_fileName);
            journal.Write(new List<object> { "a", "b", "c" });
            journal.Write(new List<object> { "a", "x" });
            Assert.Equal(new List<object> { "a", "x" }, ReadComplete());
            journal.Write(new List<object>());
            Assert.Empty(ReadComplete());
        }
        [Fact]
        public void Write_LastItemChangedInPlace_IsWrittenAgain()
        {
            PmxJournal journal = new PmxJournal(_fileName);
            int[] last = new int[] { 1 };
            List<object> items = new List<object> { "a", last };
            journal.Write(items);
            last[0] = 2;
            items.Add("b");
            journal.Write(items);
            //
            Assert.Equal(new List<object> { "a", new int[] { 2 }, "b" }, ReadComplete());
        }
        [Fact]
        public void Write_FileChangedByAnother_IsWrittenWhole()
        {
            PmxJournal journal = new PmxJournal(_fileName);
            List<object> items = new List<object> { "a", "b" };
            journal.Write(items);
            PmxJournal.WriteAll(_fileName, new List<object> { "other" });
            items.Add("c");
            journal.Write(items);
            Assert.Equal(items, ReadComplete());
        }
        [Fact]
        public void Read_CutOrDamagedFrame_ReturnsTheItemsBefore()
        {
            PmxJournal.WriteAll(_fileName, new List<object> { "a", "b" });
            byte[] bytes = File.ReadAllBytes(_fileName);
            bool isComplete;
            // Cut off
            File.WriteAllBytes(_fileName, bytes.AsSpan(0, bytes.Length - 1).ToArray());
            Assert.Equal(new List<object> { "a" }, PmxJournal.Read(_fileName, out isComplete));
            Assert.False(isComplete);
            // Damaged
            bytes[bytes.Length - 1] ^= 1;
            File.WriteAllBytes(_fileName, bytes);
            Assert.Equal(new List<object> { "a" }, PmxJournal.Read(_fileName, out isComplete));
            Assert.False(isComplete);
        }
        [Fact]
        public void Read_OtherFile_Throws()
        {
            File.WriteAllText(_fileName, "not a journal");
            Assert.False(PmxJournal.IsJournal(_fileName));
            Assert.Throws<PmxStorageException>(() => PmxJournal.Read(_fileName, out _));
        }
        [Fact]
        public void MoveTo_GoesOnAppendingToTheNewFile()
        {
            string newFileName = _folder.GetFileName("moved.pmh");
            PmxJournal journal = new PmxJournal(_fileName);
            List<object> items = new List<object> { "a" };
            journal.Write(items);
            journal.MoveTo(newFileName);
            items.Add("b");
            journal.Write(items);
            //
            Assert.False(File.Exists(_fileName));
            Assert.Equal(newFileName, journal.FileName);
            Assert.Equal(items, PmxJournal.Read(newFileName, out _));
        }
        private List<object> ReadComplete()
        {
            bool isComplete;
            List<object> items = PmxJournal.Read(_fileName, out isComplete);
            Assert.True(isComplete);
            return items;
        }
    }
}
