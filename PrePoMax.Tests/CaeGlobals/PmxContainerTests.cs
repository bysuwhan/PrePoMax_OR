// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System;
using System.IO;
using System.Text;
using CaeGlobals;
using Xunit;

namespace PrePoMax.Tests
{
    public class PmxContainerTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void WriteAndRead_KeepsEveryChunk()
        {
            byte[] document = Encoding.UTF8.GetBytes("document");
            byte[] mesh = GetBytes(2 * PmxChunk.SegmentLength + 5);
            PmxContainer container = new PmxContainer("PrePoMax v3.0.0");
            container.Add("document", document, 0);
            container.Add("mesh", mesh, 3);
            container.Add("results/Čas", new byte[0], 3);
            //
            PmxContainer copy = WriteAndRead(container);
            //
            Assert.Equal("PrePoMax v3.0.0", copy.ProgramName);
            Assert.Equal(3, copy.Chunks.Count);
            Assert.Equal(document, GetChunk(copy, "document").GetRawBytes());
            Assert.Equal(PmxChunk.CodecNone, GetChunk(copy, "document").Codec);
            Assert.Equal(mesh, GetChunk(copy, "mesh").GetRawBytes());
            Assert.Equal(PmxChunk.CodecZstd, GetChunk(copy, "mesh").Codec);
            Assert.Equal(mesh.Length, GetChunk(copy, "mesh").RawLength);
            Assert.True(GetChunk(copy, "mesh").StoredLength < mesh.Length / 2);
            Assert.Empty(GetChunk(copy, "results/Čas").GetRawBytes());
            Assert.False(copy.TryGetChunk("Mesh", out _));
        }
        [Fact]
        public void Add_RepeatedName_Throws()
        {
            PmxContainer container = new PmxContainer("Test");
            container.Add("mesh", new byte[1], 0);
            Assert.Throws<ArgumentException>(() => container.Add("mesh", new byte[1], 0));
        }
        [Fact]
        public void Write_LongProgramName_IsCut()
        {
            PmxContainer copy = WriteAndRead(new PmxContainer(new string('a', 50)));
            Assert.Equal(new string('a', PmxContainer.ProgramNameLength), copy.ProgramName);
            Assert.Empty(copy.Chunks);
        }
        [Fact]
        public void Read_DamagedChunk_IsNamedAndTheOthersStillRead()
        {
            PmxContainer container = new PmxContainer("Test");
            container.Add("first", GetBytes(1000), 3);
            container.Add("second", GetBytes(2000), 3);
            byte[] bytes = Write(container);
            bytes[PmxContainer.HeaderLength + 20] ^= 0xFF;
            //
            PmxContainer copy = PmxContainer.Read(new MemoryStream(bytes));
            //
            Assert.False(GetChunk(copy, "first").IsIntact());
            PmxStorageException exception =
                Assert.Throws<PmxStorageException>(() => GetChunk(copy, "first").GetRawBytes());
            Assert.Contains("'first'", exception.Message);
            Assert.Equal(GetBytes(2000), GetChunk(copy, "second").GetRawBytes());
        }
        [Fact]
        public void Read_UnusableFile_Throws()
        {
            PmxContainer container = new PmxContainer("Test");
            container.Add("mesh", GetBytes(1000), 3);
            byte[] bytes = Write(container);
            // Cut off
            AssertReadThrows(bytes.AsSpan(0, bytes.Length - 1).ToArray(), "table of contents is missing");
            AssertReadThrows(bytes.AsSpan(0, 10).ToArray(), "not a PrePoMax container");
            // Damaged table
            byte[] damaged = (byte[])bytes.Clone();
            damaged[damaged.Length - 1] ^= 1;
            AssertReadThrows(damaged, "table of contents is damaged");
            // Other magic
            damaged = (byte[])bytes.Clone();
            damaged[0] = (byte)'X';
            AssertReadThrows(damaged, "not a PrePoMax container");
            // Newer version
            damaged = (byte[])bytes.Clone();
            damaged[4] = PmxContainer.ContainerVersion + 1;
            AssertReadThrows(damaged, "newer version");
        }
        [Fact]
        public void IsContainer_RecognizesTheFile()
        {
            using (TemporaryFolder folder = new TemporaryFolder())
            {
                string containerFile = folder.GetFileName("model.pmx");
                string shortFile = folder.GetFileName("short.pmx");
                File.WriteAllBytes(containerFile, Write(new PmxContainer("PrePoMax v3.0.0")));
                File.WriteAllText(shortFile, "PM");
                //
                Assert.True(PmxContainer.IsContainer(containerFile));
                Assert.False(PmxContainer.IsContainer(shortFile));
                Assert.Equal("PrePoMax v3.0.0", PmxContainer.ReadProgramName(containerFile));
                Assert.Null(PmxContainer.ReadProgramName(shortFile));
            }
        }
        private static void AssertReadThrows(byte[] bytes, string message)
        {
            PmxStorageException exception =
                Assert.Throws<PmxStorageException>(() => PmxContainer.Read(new MemoryStream(bytes)));
            Assert.Contains(message, exception.Message);
        }
        private static PmxChunk GetChunk(PmxContainer container, string name)
        {
            PmxChunk chunk;
            Assert.True(container.TryGetChunk(name, out chunk));
            return chunk;
        }
        private static PmxContainer WriteAndRead(PmxContainer container)
        {
            return PmxContainer.Read(new MemoryStream(Write(container)));
        }
        private static byte[] Write(PmxContainer container)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                container.Write(stream);
                return stream.ToArray();
            }
        }
        private static byte[] GetBytes(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i / 7);
            return bytes;
        }
    }
}
