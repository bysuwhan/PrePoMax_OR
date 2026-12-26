// PrePoMax - Copyright (C) 2016-2026 Matej Borovinšek
//
// Licensed under the terms defined in the LICENSE file located in the root directory of this source code.
//
// Source code: https://github.com/PrePoMax/PrePoMax
//
// Author: Matej Borovinšek
// Contributors:

using System.IO;
using System.Text;
using QuantumConcepts.Formats.StereoLithography;
using Xunit;

namespace PrePoMax.Tests
{
    public class STLDocumentTests
    {
        // Methods                                                                                                                  
        [Fact]
        public void Text_WriteAndRead_KeepsTheFacets()
        {
            STLDocument document = CreateDocument();
            using (MemoryStream stream = new MemoryStream())
            {
                document.WriteText(stream);
                //
                Assert.True(STLDocument.IsText(stream));
                STLDocument copy = STLDocument.Read(stream);
                Assert.Equal("Part 1", copy.Name);
                Assert.True(document.Equals(copy));
            }
        }
        [Fact]
        public void Binary_WriteAndRead_KeepsTheFacetsAndTheirAttributes()
        {
            STLDocument document = CreateDocument();
            using (MemoryStream stream = new MemoryStream())
            {
                document.WriteBinary(stream);
                //
                Assert.Equal(80 + 4 + 2 * 50, stream.Length);
                Assert.True(STLDocument.IsBinary(stream));
                STLDocument copy = STLDocument.Read(stream);
                Assert.True(document.Equals(copy));
                Assert.Equal(12, copy.Facets[1].AttributeByteCount);
            }
        }
        [Fact]
        public void Read_Text_AcceptsExponentsAndIndentation()
        {
            STLDocument document = STLDocument.Read("solid cube\n" +
                                                    "facet normal 0 0 1\nouter loop\n" +
                                                    "   vertex  5.417830e-001  2.5E+1 -4\n" +
                                                    "\tvertex 1 0 0\n vertex 0 1 0\nendloop\nendfacet\nendsolid cube");
            //
            Assert.Equal("cube", document.Name);
            Facet facet = Assert.Single(document.Facets);
            Assert.Equal(1, facet.Normal.Z);
            Assert.True(new Vertex(0.541783f, 25, -4).Equals(facet.Vertices[0]));
        }
        [Fact]
        public void Read_BinaryWithATextHeader_NeedsTheFallback()
        {
            byte[] bytes;
            using (MemoryStream stream = new MemoryStream())
            {
                CreateDocument().WriteBinary(stream);
                bytes = stream.ToArray();
            }
            Encoding.ASCII.GetBytes("solid").CopyTo(bytes, 0);
            //
            Assert.True(STLDocument.IsText(new MemoryStream(bytes)));
            Assert.Equal(2, STLDocument.Read(new MemoryStream(bytes), true).Facets.Count);
        }
        [Fact]
        public void Equals_OtherVertex_IsFalse()
        {
            STLDocument document = CreateDocument();
            STLDocument other = CreateDocument();
            Assert.True(document.Equals(other));
            other.Facets[1].Vertices[2].Shift(new Vertex(0, 0, 1));
            Assert.False(document.Equals(other));
        }
        [Fact]
        public void Read_EmptyText_ReturnsNull()
        {
            Assert.Null(STLDocument.Read(""));
        }
        private static STLDocument CreateDocument()
        {
            Vertex[] first = new Vertex[] { new Vertex(0, 0, 0), new Vertex(0.1f, 0, 0), new Vertex(0, 1E-7f, 0) };
            Vertex[] second = new Vertex[] { new Vertex(0, 0, -5), new Vertex(123456.7f, 0, 0), new Vertex(0, 1, 0) };
            Facet[] facets = new Facet[]
            {
                new Facet(new Normal(0, 0, 1), first, 0),
                new Facet(new Normal(0, -1, 0), second, 12)
            };
            return new STLDocument("Part 1", facets);
        }
    }
}
