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
using System.Drawing;
using CaeGlobals;
using CaeMesh;
using Xunit;

namespace PrePoMax.Tests
{
    public class PmxObjectSerializerTests : StaticStateTest
    {
        // Variables                                                                                                                
        private readonly PmxObjectSerializer _serializer = new PmxObjectSerializer();


        // Methods                                                                                                                  
        public static IEnumerable<object[]> GetValues()
        {
            yield return new object[] { true };
            yield return new object[] { int.MinValue };
            yield return new object[] { long.MaxValue };
            yield return new object[] { 0.1 };
            yield return new object[] { double.NaN };
            yield return new object[] { double.NegativeInfinity };
            yield return new object[] { 1.5f };
            yield return new object[] { "Borovinšek \0 \U0001F600" };
            yield return new object[] { "" };
            yield return new object[] { new DateTime(2026, 12, 26, 1, 2, 3) };
            yield return new object[] { Color.FromArgb(10, 20, 30, 40) };
            yield return new object[] { UnitSystemType.MM_TON_S_C };
            yield return new object[] { new int[] { 1, -2, 3 } };
            yield return new object[] { new double[][] { new double[] { 1 }, null, new double[0] } };
            yield return new object[] { new int[,] { { 1, 2, 3 }, { 4, 5, 6 } } };
            yield return new object[] { new List<string> { "a", null } };
        }
        [Theory]
        [MemberData(nameof(GetValues), DisableDiscoveryEnumeration = true)]
        public void Clone_KeepsValueAndType(object value)
        {
            object copy = _serializer.Clone(value);
            //
            Assert.IsType(value.GetType(), copy);
            Assert.Equal(value, copy);
        }
        [Fact]
        public void Clone_Null_IsNull()
        {
            Assert.Null(_serializer.Clone<object>(null));
            byte[] bytes = _serializer.SerializeToBytes(null);
            Assert.Null(_serializer.DeserializeFromBytes(bytes, 0, bytes.Length));
        }
        [Fact]
        public void Clone_Dictionary_KeepsItsComparer()
        {
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "Part", 7 } };
            Dictionary<string, int> copy = _serializer.Clone(values);
            //
            Assert.Equal(7, copy["PART"]);
        }
        [Fact]
        public void Clone_OrderedDictionary_KeepsTheOrder()
        {
            CaeGlobals.OrderedDictionary<string, int> values = new CaeGlobals.OrderedDictionary<string, int>("Values");
            values.Add("z", 1);
            values.Add("a", 2);
            values.Add("m", 3);
            //
            Assert.Equal(new string[] { "z", "a", "m" }, _serializer.Clone(values).Keys);
        }
        [Fact]
        public void Clone_StoredType_SkipsNonSerializedFieldsAndKeepsPrivateOnes()
        {
            StoredItem copy = _serializer.Clone(new StoredItem("first") { Cache = 9 });
            //
            Assert.Equal("first", copy.Name);
            Assert.Equal(0, copy.Cache);
        }
        [Fact]
        public void Clone_DerivedType_KeepsTheFieldsOfBothClasses()
        {
            StoredItem item = new DerivedStoredItem("derived", 2.5);
            DerivedStoredItem copy = Assert.IsType<DerivedStoredItem>(_serializer.Clone(item));
            //
            Assert.Equal("derived", copy.Name);
            Assert.Equal(2.5, copy.Value);
        }
        [Fact]
        public void Clone_SharedAndCircularReferences_StayOneObject()
        {
            StoredItem first = new StoredItem("first");
            StoredItem second = new StoredItem("second") { Next = first };
            first.Next = second;
            //
            List<StoredItem> copy = _serializer.Clone(new List<StoredItem> { first, second, first });
            //
            Assert.NotSame(first, copy[0]);
            Assert.Same(copy[0], copy[2]);
            Assert.Same(copy[1], copy[0].Next);
            Assert.Same(copy[0], copy[1].Next);
        }
        [Fact]
        public void Clone_BoundingBox_KeepsTheTag()
        {
            BoundingBox box = new BoundingBox(new double[] { 0, 1, 2, 3, 4, 5 }) { Tag = "Part-1" };
            BoundingBox copy = _serializer.Clone(box);
            //
            Assert.Equal(new double[] { 0.5, 2.5, 4.5 }, copy.GetCenter());
            Assert.Equal("Part-1", copy.Tag);
        }
        [Fact]
        public void Clone_UnitSystem_KeepsTheUnits()
        {
            UnitSystem copy = _serializer.Clone(new UnitSystem(UnitSystemType.IN_LB_S_F));
            //
            Assert.Equal(UnitSystemType.IN_LB_S_F, copy.UnitSystemType);
            Assert.Equal("in", copy.LengthUnitAbbreviation);
        }
        [Fact]
        public void Serialize_TypeWithoutANumber_Throws()
        {
            Assert.Throws<PmxStorageException>(() => _serializer.SerializeToBytes(new Version(1, 2)));
        }
        [Fact]
        public void Deserialize_OtherOrNewerData_Throws()
        {
            byte[] bytes = _serializer.SerializeToBytes("text");
            byte[] newer = (byte[])bytes.Clone();
            newer[4] = PmxObjectSerializer.FormatVersion + 1;
            //
            Assert.True(PmxObjectSerializer.IsPayload(bytes, 0, bytes.Length));
            Assert.Throws<PmxStorageException>(() => _serializer.DeserializeFromBytes(new byte[10], 0, 10));
            Assert.Throws<PmxStorageException>(() => _serializer.DeserializeFromBytes(newer, 0, newer.Length));
        }
        [Fact]
        public void Deserialize_FromTheMiddleOfABuffer()
        {
            byte[] bytes = _serializer.SerializeToBytes("text");
            byte[] buffer = new byte[bytes.Length + 20];
            bytes.CopyTo(buffer, 10);
            Assert.Equal("text", _serializer.DeserializeFromBytes(buffer, 10, bytes.Length));
        }
    }
}
