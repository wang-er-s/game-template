using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ET;
using NUnit.Framework;

namespace ET
{
    public class TlvNode2
    {
        public int Value = 42;
        public TlvNode3 Child = new TlvNode3();
        public ObservableList<long> Values = new ObservableList<long>();
    }
    public class TlvNode3 { public TlvNode4 Child = new TlvNode4(); }
    public class TlvNode4 { public TlvNode5 Child = new TlvNode5(); }
    public class TlvNode5 { public TlvNode6 Child = new TlvNode6(); }
    public class TlvNode6 { public TlvNode7 Child = new TlvNode7(); }
    public class TlvNode7 { public TlvNode8 Child = new TlvNode8(); }
    public class TlvNode8 { public int Value = 8; }
}

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public class SaveTlvNestedTests
    {
        private readonly IPlayerDocumentCodec<HuntingModuleData> codec = SyntheticHuntingCodec.Instance;
        private static byte[] Field(int tag, byte kind, byte[] value) => SaveTlvCodecTests.Field(tag, kind, value);
        private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
        private static byte[] I32(int value) { byte[] b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, value); return b; }
        private static byte[] I64(long value) { byte[] b = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, value); return b; }
        private static byte[] ObjectList(params byte[][] items) => Join(new[] { I32(items.Length) }.Concat(items.Select(item => Join(I32(item.Length), item))).ToArray());
        private static byte[] LongList(int count) { byte[] b = new byte[4 + count * 8]; BinaryPrimitives.WriteUInt32LittleEndian(b, (uint)count); return b; }
        private static ObservableList<long> Values(int count) { var value = new ObservableList<long>(); for (int i = 0; i < count; i++) value.Add(i); return value; }
        private static ObservableDictionary<long, int> Map(int count) { var value = new ObservableDictionary<long, int>(); for (int i = 0; i < count; i++) value.Add(i, i); return value; }
        private static byte[] MapBytes(int count) { byte[] b = new byte[4 + count * 12]; BinaryPrimitives.WriteUInt32LittleEndian(b, (uint)count); for (int i = 0; i < count; i++) BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(4 + 12 * i, 8), i); return b; }

        [Test]
        public void DictionaryGoldenSignedOrderAndInsertionIndependence()
        {
            var a = new HuntingModuleData();
            a.Map.Add(long.MaxValue, int.MaxValue);
            a.Map.Add(0, 0);
            a.Map.Add(long.MinValue, int.MinValue);
            a.Map.Add(-1, -7);
            var b = new HuntingModuleData();
            foreach (long key in new[] { -1L, long.MinValue, 0L, long.MaxValue }) b.Map.Add(key, a.Map[key]);
            byte[] expected = Field(19, 7, Join(I32(4), I64(long.MinValue), I32(int.MinValue), I64(-1), I32(-7), I64(0), I32(0), I64(long.MaxValue), I32(int.MaxValue)));
            Assert.That(this.codec.Encode(a), Is.EqualTo(this.codec.Encode(b)));
            Assert.That(this.codec.Encode(a).Skip(this.codec.Encode(a).Length - expected.Length), Is.EqualTo(expected));
            Assert.That(this.codec.Decode(expected).Map, Is.EquivalentTo(a.Map));
            Assert.That(a.Map.Keys, Is.EqualTo(new[] { long.MaxValue, 0L, long.MinValue, -1L }));
            a.Map = null;
            Assert.That(this.codec.Decode(this.codec.Encode(a)).Map, Is.Empty);
            Assert.That(a.Map, Is.Null);
        }

        private static IEnumerable<byte[]> InvalidMaps()
        {
            yield return I32(-1);
            yield return I32(1);
            yield return new byte[3];
            yield return Join(I32(0), I64(0), I32(0));
            yield return Join(I32(2), I64(1), I32(1), I64(1), I32(2));
            yield return Join(I32(2), I64(0), I32(1), I64(-1), I32(2));
            yield return Join(I32(1), I64(0), new byte[3]);
        }
        [TestCaseSource(nameof(InvalidMaps))]
        public void ActiveMapRejectsDuplicatesDisorderCountsAndTruncation(byte[] value)
        {
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(19, 7, value)));
        }

        [Test]
        public void PlayerUtf8FallbackAndSessionFieldsNeverMutateInputOrPayload()
        {
            var player = new PlayerModuleDocumentCodec();
            var data = new PlayerModuleData { Name = "中文\U0001F680" };
            Assert.That(player.Decode(Field(1, 4, Encoding.UTF8.GetBytes(data.Name))).Name, Is.EqualTo(data.Name));
            byte[] bytes = player.Encode(data);
            data.UserId = "session-u"; data.PersonaId = "session-p"; data.Gm = true;
            Assert.That(player.Encode(data), Is.EqualTo(bytes));
            var decoded = player.Decode(bytes);
            Assert.That(decoded.UserId, Is.Null); Assert.That(decoded.PersonaId, Is.Null); Assert.That(decoded.Gm, Is.False);
            data.Name = null;
            Assert.That(player.Decode(player.Encode(data)).Name, Is.EqualTo("Player"));
            Assert.That(data.Name, Is.Null);
            data.Name = ""; Assert.That(player.Decode(player.Encode(data)).Name, Is.Empty);
            data.Name = new string('x', SaveTlv.MaxStringBytes);
            Assert.That(player.Decode(player.Encode(data)).Name.Length, Is.EqualTo(SaveTlv.MaxStringBytes));
            data.Name += "x"; Assert.Throws<PlayerDocumentDataException>(() => player.Encode(data));
            data.Name = "\ud800"; Assert.Throws<PlayerDocumentDataException>(() => player.Encode(data));
            foreach (byte[] bad in new[] { new byte[] { 0xff }, new byte[] { 0xf0, 0x9f }, new byte[] { 0xed, 0xa0, 0x80 }, new byte[65537] })
                Assert.Throws<PlayerDocumentDataException>(() => player.Decode(Field(1, 4, bad)));
        }

        private static IEnumerable<byte[]> InvalidObjectLists()
        {
            yield return I32(-1);
            yield return I32(1);
            yield return new byte[3];
            yield return Join(I32(1), I32(-1));
            yield return Join(I32(1), I32(1));
            yield return Join(I32(0), I32(0));
            yield return ObjectList(new byte[] { 1 });
            yield return ObjectList(Join(Field(1, 1, I32(1)), Field(1, 1, I32(2))));
            yield return ObjectList(Join(Field(2, 1, I32(1)), Field(1, 1, I32(2))));
            yield return ObjectList(new byte[] { 1, 0, 1, 255, 255, 255, 255 });
            // First child tries to consume the next child's length/body.
            yield return Join(I32(2), I32(7), new byte[] { 1, 0, 1, 4, 0, 0, 0 }, I32(4), I32(1));
        }
        [TestCaseSource(nameof(InvalidObjectLists))]
        public void ObjectListRejectsMalformedListsAndChildren(byte[] bytes)
        {
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(17, 9, bytes)));
        }

        [Test]
        public void DirectAndListObjectsHaveIndependentDefaultsRetirementAndStrictUnknowns()
        {
            byte[] child = Join(Field(1, 1, I32(0)), Field(2, 5, I32(int.MaxValue)));
            byte[] payload = Join(Field(15, 8, child), Field(17, 9, ObjectList(child, Array.Empty<byte>())));
            var data = this.codec.Decode(payload);
            Assert.That(data.Child.Value, Is.Zero);
            Assert.That(data.Children[0].Value, Is.Zero);
            Assert.That(data.Children[1].Value, Is.EqualTo(42));
            Assert.That(data.Child, Is.Not.SameAs(data.Children[0]));
            Assert.That(data.Children[0], Is.Not.SameAs(data.Children[1]));
            byte[] clean = this.codec.Encode(data);
            var expected = new HuntingModuleData { Child = new TlvNode2 { Value = 0 }, Children = new ObservableList<TlvNode2> { new TlvNode2 { Value = 0 }, new TlvNode2() } };
            Assert.That(clean, Is.EqualTo(this.codec.Encode(expected)));
            Assert.That(this.codec.Decode(Field(15, 8, Array.Empty<byte>())).Child.Value, Is.EqualTo(42));
            Assert.That(this.codec.Decode(Field(15, 8, Field(5, 1, I32(0)))).Child.Value, Is.EqualTo(42));
            Assert.That(this.codec.Decode(Field(17, 9, ObjectList(Field(5, 1, I32(0))))).Children[0].Value, Is.EqualTo(42));
            foreach (byte[] bad in new[] { Join(Field(1, 1, I32(0)), Field(1, 1, I32(1))), new byte[] { 1 }, Field(2, 1, new byte[3]) })
            {
                Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(15, 8, bad)));
                Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(17, 9, ObjectList(bad))));
            }
            // A child field cannot cross its parent even if the root has enough bytes.
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Join(Field(15, 8, new byte[] { 1, 0, 1, 4, 0, 0, 0 }), Field(17, 9, ObjectList()))));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(new HuntingModuleData { Child = null }));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(new HuntingModuleData { Children = new ObservableList<TlvNode2> { null } }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RealGeneratedEightLevelPathsAndRecursiveRetiredDepth(bool list)
        {
            var original = new HuntingModuleData();
            original.Child.Child.Child.Child.Child.Child.Child.Value = 123;
            original.Children.Add(original.Child);
            var decoded = this.codec.Decode(this.codec.Encode(original));
            Assert.That(decoded.Child.Child.Child.Child.Child.Child.Child.Value, Is.EqualTo(123));
            Assert.That(decoded.Children[0].Child.Child.Child.Child.Child.Child.Value, Is.EqualTo(123));
            Assert.That(decoded.Children[0], Is.Not.SameAs(decoded.Child));
            // Retired schema-free scanning enters each object, including zero-byte objects.
            byte[] nested = Array.Empty<byte>();
            for (int i = 0; i < 6; i++) nested = list ? Field(1, 9, ObjectList(nested)) : Field(1, 8, nested);
            byte[] atEight = Field(2, list ? (byte)9 : (byte)8, list ? ObjectList(nested) : nested);
            Assert.DoesNotThrow(() => this.codec.Decode(atEight));
            byte[] over = Field(2, list ? (byte)9 : (byte)8, list ? ObjectList(Field(1, 8, nested)) : Field(1, 8, nested));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(over));
            var writer = new SaveTlvWriter("depth");
            for (int depth = 1; depth <= 8; depth++) writer.EnterObject(depth);
            Assert.Throws<PlayerDocumentDataException>(() => writer.EnterObject(9));
        }

        [Test]
        public void RetiredNestedStructuresUseSameHeadersBoundariesAndSharedBudget()
        {
            byte[] retired = Field(2, 8, Join(Field(1, 5, I32(int.MaxValue)), Field(2, 7, Join(I32(2), I64(1), I32(0), I64(-1), I32(0))), Field(3, 9, ObjectList(Array.Empty<byte>(), Field(99, 3, new byte[] { 1 })))));
            // Retired map ordering is schema semantics; structural scanning checks count/stride/budget.
            Assert.That(this.codec.Encode(this.codec.Decode(retired)), Is.EqualTo(this.codec.Encode(new HuntingModuleData())));
            foreach (byte[] bad in new[] {
                Field(2, 7, I32(-1)), Field(2, 7, I32(1)), Field(2, 7, Join(I32(0), I64(1), I32(0))),
                Field(2, 8, Field(0, 1, I32(0))), Field(2, 8, Join(Field(1, 1, I32(0)), Field(1, 1, I32(0)))),
                Field(2, 8, Field(1, 255, Array.Empty<byte>())), Field(2, 9, Join(I32(1), I32(-1))),
                Field(2, 9, ObjectList(new byte[] { 1 })), Field(2, 8, Field(1, 4, new byte[] { 0xff })),
                Field(2, 8, Join(Enumerable.Range(1, 129).Select(t => Field(t, 1, I32(0))).ToArray())) })
                Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(bad));
            byte[] fields128 = Join(Enumerable.Range(1, 128).Select(t => Field(t, 1, I32(0))).ToArray());
            Assert.DoesNotThrow(() => this.codec.Decode(Field(2, 8, fields128)));
            byte[] fourLists = Join(Enumerable.Range(1, 4).Select(t => Field(t, 6, LongList(16384))).ToArray());
            Assert.DoesNotThrow(() => this.codec.Decode(Field(2, 8, fourLists)));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Join(Field(2, 8, fourLists), Field(5, 6, LongList(1)))));
            // Valid unknown nested structures are skipped safely and enforce the same 128-field limit.
            Assert.That(this.codec.Encode(this.codec.Decode(Field(14, 8, fields128))), Is.EqualTo(this.codec.Encode(new HuntingModuleData())));
            Assert.That(this.codec.Encode(this.codec.Decode(Field(15, 8, Field(5, 8, fields128)))), Is.EqualTo(this.codec.Encode(new HuntingModuleData())));
            byte[] fields129 = Join(Enumerable.Range(1, 129).Select(t => Field(t, 1, I32(0))).ToArray());
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(14, 8, fields129)));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(15, 8, Field(5, 8, fields129))));
        }

        [Test]
        public void MapsAndObjectListsEnforceCountsBeforeAllocationAndNestedTotalBudget()
        {
            var data = new HuntingModuleData { Map = Map(16384) };
            Assert.That(this.codec.Decode(this.codec.Encode(data)).Map.Count, Is.EqualTo(16384));
            Assert.That(this.codec.Decode(Field(19, 7, MapBytes(16384))).Map.Count, Is.EqualTo(16384));
            data.Map.Add(16384, 0);
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(data));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(19, 7, MapBytes(16385))));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(2, 7, MapBytes(16385))));
            var listData = new HuntingModuleData();
            for (int i = 0; i < 16384; i++) listData.Children.Add(new TlvNode2());
            Assert.That(this.codec.Decode(this.codec.Encode(listData)).Children.Count, Is.EqualTo(16384));
            byte[] emptyObjects = ObjectList(Enumerable.Repeat(Array.Empty<byte>(), 16384).ToArray());
            Assert.That(this.codec.Decode(Field(17, 9, emptyObjects)).Children.Count, Is.EqualTo(16384));
            listData.Children.Add(new TlvNode2()); Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(listData));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Field(17, 9, ObjectList(Enumerable.Repeat(Array.Empty<byte>(), 16385).ToArray()))));
            data = new HuntingModuleData { First = Values(16384), Second = Values(16384), Third = Values(16384), Map = Map(16383) };
            data.Children.Add(new TlvNode2()); // 3*16384 + 16383 map pairs + one object item = 65536.
            Assert.DoesNotThrow(() => this.codec.Decode(this.codec.Encode(data)));
            byte[] atLimit = Join(Field(5, 6, LongList(16384)), Field(7, 6, LongList(16384)), Field(9, 6, LongList(16384)), Field(17, 9, ObjectList(Array.Empty<byte>())), Field(19, 7, MapBytes(16383)));
            Assert.DoesNotThrow(() => this.codec.Decode(atLimit));
            data.Children[0].Values.Add(1);
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(data));
            byte[] over = Join(Field(5, 6, LongList(16384)), Field(7, 6, LongList(16384)), Field(9, 6, LongList(16384)), Field(17, 9, ObjectList(Field(4, 6, LongList(1)))), Field(19, 7, MapBytes(16383)));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(over));
            data.Children.Clear(); data.Child.Values.Add(1);
            Assert.DoesNotThrow(() => this.codec.Decode(this.codec.Encode(data)));
            data.Child.Values.Add(2); Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(data));
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Decode(Join(Field(5, 6, LongList(16384)), Field(7, 6, LongList(16384)), Field(9, 6, LongList(16384)), Field(15, 8, Field(4, 6, LongList(2))), Field(19, 7, MapBytes(16383)))));
        }

        [Test]
        public void MapsObjectsAndListsDoNotNotifyOrReuseSourceContainersEvenOnFailure()
        {
            var data = new HuntingModuleData(); data.Map.Add(-1, 1); data.Children.Add(new TlvNode2()); data.Child.Values.Add(2);
            int old = 0, fresh = 0;
            data.Map.AddDataChangedListener(() => old++); data.Children.AddDataChangedListener(() => old++); data.Child.Values.AddDataChangedListener(() => old++);
            var decoded = this.codec.Decode(this.codec.Encode(data));
            Assert.That(old, Is.Zero);
            Assert.That(decoded.Map, Is.Not.SameAs(data.Map)); Assert.That(decoded.Children, Is.Not.SameAs(data.Children)); Assert.That(decoded.Child, Is.Not.SameAs(data.Child));
            decoded.Map.AddDataChangedListener(() => fresh++); decoded.Children.AddDataChangedListener(() => fresh++); decoded.Child.Values.AddDataChangedListener(() => fresh++);
            decoded.Map.Add(2, 2); decoded.Children.Add(new TlvNode2()); decoded.Child.Values.Add(3);
            Assert.That(fresh, Is.EqualTo(3)); Assert.That(old, Is.Zero);
            data.Children[0] = null; old = 0;
            Assert.Throws<PlayerDocumentDataException>(() => this.codec.Encode(data)); Assert.That(old, Is.Zero);
        }
    }
}
