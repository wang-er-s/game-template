using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using ET;
using ET.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

[assembly: InternalsVisibleTo("SyntheticHuntingCodecAsm")]

namespace ET
{
    public class HuntingModuleData
    {
        public bool Enabled = true;
        public string Name = "Player";
        public ObservableList<long> First = new ObservableList<long>();
        public ObservableList<long> Second = new ObservableList<long>();
        public ObservableList<long> Third = new ObservableList<long>();
        public ObservableList<long> Fourth = new ObservableList<long>();
        public ObservableList<long> Fifth = new ObservableList<long>();
        public TlvNode2 Child = new TlvNode2();
        public ObservableList<TlvNode2> Children = new ObservableList<TlvNode2>();
        public ObservableDictionary<long, int> Map = new ObservableDictionary<long, int>();
    }
}

namespace PlayerDataStore.Tests
{
    internal static class SyntheticHuntingCodec
    {
        private static readonly Lazy<IPlayerDocumentCodec<HuntingModuleData>> Cached = new Lazy<IPlayerDocumentCodec<HuntingModuleData>>(Build);
        internal static IPlayerDocumentCodec<HuntingModuleData> Instance => Cached.Value;

        private static IPlayerDocumentCodec<HuntingModuleData> Build()
        {
            const string modelSource = @"
namespace ET {
    public enum GameModuleEnum { Hunting = 9 }
    public interface IPlayerDocumentCodec<T> { int ModuleId { get; } int SchemaVersion { get; } T CreateDefault(); byte[] Encode(T data); T Decode(byte[] payload); }
    public class ObservableList<T> : global::System.Collections.Generic.List<T> { }
    public class ObservableDictionary<K, V> : global::System.Collections.Generic.Dictionary<K, V> { }
    public sealed class SaveDocumentAttribute : global::System.Attribute { public SaveDocumentAttribute(GameModuleEnum module, int maxTag = 0) { } }
    public sealed class SaveObjectAttribute : global::System.Attribute { public SaveObjectAttribute(int maxTag = 0) { } }
    public sealed class SaveFieldAttribute : global::System.Attribute { public SaveFieldAttribute(int tag) { } }
    [SaveDocument(GameModuleEnum.Hunting, 19)]
    public class HuntingModuleData {
        [SaveField(1)] public bool Enabled = true;
        [SaveField(3)] public string Name = ""Player"";
        [SaveField(5)] public ObservableList<long> First = new ObservableList<long>();
        [SaveField(7)] public ObservableList<long> Second = new ObservableList<long>();
        [SaveField(9)] public ObservableList<long> Third = new ObservableList<long>();
        [SaveField(11)] public ObservableList<long> Fourth = new ObservableList<long>();
        [SaveField(13)] public ObservableList<long> Fifth = new ObservableList<long>();
        [SaveField(15)] public TlvNode2 Child = new TlvNode2();
        [SaveField(17)] public ObservableList<TlvNode2> Children = new ObservableList<TlvNode2>();
        [SaveField(19)] public ObservableDictionary<long, int> Map = new ObservableDictionary<long, int>();
    }
    [SaveObject(4)]
    public class TlvNode2 {
        [SaveField(1)] public int Value = 42;
        [SaveField(3)] public TlvNode3 Child = new TlvNode3();
        [SaveField(4)] public ObservableList<long> Values = new ObservableList<long>();
    }
    [SaveObject(1)] public class TlvNode3 { [SaveField(1)] public TlvNode4 Child = new TlvNode4(); }
    [SaveObject(1)] public class TlvNode4 { [SaveField(1)] public TlvNode5 Child = new TlvNode5(); }
    [SaveObject(1)] public class TlvNode5 { [SaveField(1)] public TlvNode6 Child = new TlvNode6(); }
    [SaveObject(1)] public class TlvNode6 { [SaveField(1)] public TlvNode7 Child = new TlvNode7(); }
    [SaveObject(1)] public class TlvNode7 { [SaveField(1)] public TlvNode8 Child = new TlvNode8(); }
    [SaveObject(1)] public class TlvNode8 { [SaveField(1)] public int Value = 8; }
}";
            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            string[] platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator);
            MetadataReference[] platformRefs = platform.Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) ||
                new[] { "mscorlib.dll", "netstandard.dll" }.Contains(Path.GetFileName(p))).Select(p => MetadataReference.CreateFromFile(p)).ToArray();
            var genComp = CSharpCompilation.Create("SyntheticHuntingGen", new[] { CSharpSyntaxTree.ParseText(modelSource, parse) }, platformRefs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { new SaveDocumentGenerator() }, parseOptions: parse);
            driver = driver.RunGeneratorsAndUpdateCompilation(genComp, out _, out _);
            string codecSource = driver.GetRunResult().Results.Single().GeneratedSources.Single(s => s.HintName == "ET.HuntingModuleDocumentCodec.g.cs").SourceText.ToString()
                .Replace("(int)global::ET.GameModuleEnum.@Hunting", "9");
            MetadataReference[] emitRefs = platformRefs.Concat(new[] { MetadataReference.CreateFromFile(typeof(HuntingModuleData).Assembly.Location) }).ToArray();
            var emitComp = CSharpCompilation.Create("SyntheticHuntingCodecAsm", new[] { CSharpSyntaxTree.ParseText(codecSource, parse) }, emitRefs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            using var ms = new MemoryStream();
            var emit = emitComp.Emit(ms);
            if (!emit.Success) throw new InvalidOperationException(string.Join("\n", emit.Diagnostics));
            Assembly asm = Assembly.Load(ms.ToArray());
            return (IPlayerDocumentCodec<HuntingModuleData>)Activator.CreateInstance(asm.GetType("ET.HuntingModuleDocumentCodec", true));
        }
    }

    [TestFixture]
    [Category("Code")]
    public class SaveTlvCodecTests
    {
        private readonly RankModuleDocumentCodec rank = new RankModuleDocumentCodec();
        private readonly IPlayerDocumentCodec<HuntingModuleData> hunting = SyntheticHuntingCodec.Instance;

        internal static byte[] Field(int tag, byte kind, byte[] value)
        {
            byte[] bytes = new byte[7 + value.Length];
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0, 2), (ushort)tag);
            bytes[2] = kind;
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(3, 4), (uint)value.Length);
            value.CopyTo(bytes, 7);
            return bytes;
        }

        private static byte[] Join(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
        private static byte[] I32(int value) { byte[] b = new byte[4]; BinaryPrimitives.WriteInt32LittleEndian(b, value); return b; }
        private static byte[] I64(long value) { byte[] b = new byte[8]; BinaryPrimitives.WriteInt64LittleEndian(b, value); return b; }
        private static byte[] ListBytes(int count)
        {
            byte[] bytes = new byte[4 + count * 8];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)count);
            return bytes;
        }
        private static ObservableList<long> List(int count)
        {
            var result = new ObservableList<long>();
            for (int i = 0; i < count; i++) result.Add(i);
            return result;
        }

        [Test]
        public void RankGoldenBytesDefaultsAndExplicitZero()
        {
            byte[] expected = {
                1,0,5,4,0,0,0,0,0,0,0,
                2,0,1,4,0,0,0,0,0,0,0,
                3,0,1,4,0,0,0,232,3,0,0
            };
            Assert.That(this.rank.Encode(new RankModuleData()), Is.EqualTo(expected));
            Assert.That(this.rank.Decode(Array.Empty<byte>()).HasRewardRank, Is.EqualTo(1000));
            byte[] zero = { 3,0,1,4,0,0,0,0,0,0,0 };
            Assert.That(this.rank.Decode(zero).HasRewardRank, Is.Zero);
            Assert.That(this.rank.Decode(Field(2, 1, I32(-1))).BestRank, Is.EqualTo(-1));
        }

        [TestCase(int.MinValue, int.MaxValue)]
        [TestCase(int.MaxValue, int.MinValue)]
        [TestCase(-1, 0)]
        public void RankIntegerExtremesAndProviders(int best, int reward)
        {
            foreach (RankProviderType provider in new[] { RankProviderType.Fake, RankProviderType.Server })
            {
                var source = new RankModuleData { ProviderType = provider, BestRank = best, HasRewardRank = reward };
                var decoded = this.rank.Decode(this.rank.Encode(source));
                Assert.That(decoded.ProviderType, Is.EqualTo(provider));
                Assert.That(decoded.BestRank, Is.EqualTo(best));
                Assert.That(decoded.HasRewardRank, Is.EqualTo(reward));
            }
            Assert.Throws<PlayerDocumentDataException>(() => this.rank.Encode(new RankModuleData { ProviderType = (RankProviderType)2 }));
            Assert.Throws<PlayerDocumentDataException>(() => this.rank.Decode(Field(1, 5, I32(-1))));
        }

        [Test]
        public void TaskIndependentGoldenListsTicksAndCounters()
        {
            byte[] payload = Join(Field(1, 6, Join(I32(3), I64(long.MinValue), I64(7), I64(7))),
                Field(2, 2, I64(long.MinValue)), Field(3, 6, Join(I32(1), I64(long.MaxValue))),
                Field(4, 2, I64(long.MaxValue)), Field(5, 6, Join(I32(1), I64(0))),
                Field(6, 2, I64(638123456789000002)), Field(7, 6, Join(I32(1), I64(-2))));
            var codec = new TaskModuleDocumentCodec();
            TaskModuleData data = codec.Decode(payload);
            Assert.That(data.DailyFinishTask, Is.EqualTo(new[] { long.MinValue, 7L, 7L }));
            Assert.That(data.WeeklyFinishTask, Is.EqualTo(new[] { long.MaxValue }));
            Assert.That(data.MonthlyFinishTask, Is.EqualTo(new[] { 0L }));
            Assert.That(data.OtherFinishTask, Is.EqualTo(new[] { -2L }));
            Assert.That(data.DailyLastResetUtcTicks, Is.EqualTo(long.MinValue));
            Assert.That(data.WeeklyLastResetUtcTicks, Is.EqualTo(long.MaxValue));
            Assert.That(data.MonthlyLastResetUtcTicks, Is.EqualTo(638123456789000002));
            Assert.That(codec.Encode(data), Is.EqualTo(payload));
            data.DailyFinishTask.Add(9);
            Assert.That(codec.Decode(codec.Encode(data)).DailyFinishTask.Last(), Is.EqualTo(9));
        }

        private static IEnumerable<byte[]> InvalidRankPayloads()
        {
            for (int size = 1; size < 7; size++) yield return new byte[size];
            yield return Join(Field(2, 1, I32(1)), new byte[] { 1 });
            yield return new byte[] { 2,0,1,255,255,255,255 };
            yield return new byte[] { 2,0,1,5,0,0,0,0,0,0,0 };
            yield return Field(2, 1, new byte[3]);
            yield return Field(2, 1, new byte[5]);
            yield return Field(0, 1, I32(1));
            yield return Join(Field(2, 1, I32(1)), Field(2, 1, I32(2)));
            yield return Join(Field(3, 1, I32(1)), Field(2, 1, I32(2)));
            yield return Field(2, 255, I32(1));
            yield return Field(2, 2, I64(1));
            yield return Field(1, 5, I32(2));
        }

        [Test]
        public void UnknownRankTagSkipsSafelyAndDoesNotReEmit()
        {
            RankModuleData decoded = this.rank.Decode(Join(Field(2, 1, I32(99)), Field(4, 1, I32(1))));
            Assert.That(decoded.BestRank, Is.EqualTo(99));
            Assert.That(this.rank.Encode(decoded), Is.EqualTo(this.rank.Encode(new RankModuleData { BestRank = 99 })));
        }

        [TestCaseSource(nameof(InvalidRankPayloads))]
        public void MalformedRankRejected(byte[] bytes)
        {
            PlayerDocumentDataException error = Assert.Throws<PlayerDocumentDataException>(() => this.rank.Decode(bytes));
            Assert.That(error.Message, Does.Contain("RankModuleData").And.Contain("tag"));
        }

        [Test]
        public void BoolStringFallbackAndStrictEncoding()
        {
            HuntingModuleData source = new HuntingModuleData { Enabled = false, Name = "" };
            var decoded = this.hunting.Decode(this.hunting.Encode(source));
            Assert.That(decoded.Enabled, Is.False);
            Assert.That(decoded.Name, Is.Empty);
            Assert.That(this.hunting.Decode(Array.Empty<byte>()).Enabled, Is.True);
            Assert.That(this.hunting.Decode(Array.Empty<byte>()).Name, Is.EqualTo("Player"));
            source.Name = null;
            Assert.That(this.hunting.Decode(this.hunting.Encode(source)).Name, Is.EqualTo("Player"));
            Assert.That(source.Name, Is.Null);
            source.Name = "中文\U0001F680";
            Assert.That(this.hunting.Decode(this.hunting.Encode(source)).Name, Is.EqualTo(source.Name));
            source.Name = "\ud800";
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Encode(source));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(1, 3, new byte[] { 2 })));
            foreach (byte[] bad in new[] { new byte[] { 0xc0, 0xaf }, new byte[] { 0xed, 0xa0, 0x80 }, new byte[] { 0xf0, 0x9f } })
                Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(3, 4, bad)));
        }

        [Test]
        public void UnknownOrRemovedFieldsValidateStructureThenDisappear()
        {
            byte[] payload = Join(Field(1, 3, new byte[] { 0 }), Field(2, 5, I32(int.MaxValue)),
                Field(3, 4, Encoding.UTF8.GetBytes("kept")), Field(4, 6, Join(I32(2), I64(7), I64(7))),
                Field(5, 6, I32(0)), Field(6, 2, I64(long.MinValue)), Field(8, 4, Encoding.UTF8.GetBytes("removed")),
                Field(10, 6, I32(0)));
            HuntingModuleData data = this.hunting.Decode(payload);
            byte[] encoded = this.hunting.Encode(data);
            Assert.That(encoded, Is.EqualTo(this.hunting.Encode(new HuntingModuleData { Enabled = false, Name = "kept" })));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Join(Field(2, 1, I32(0)), Field(2, 1, I32(0)))));
            foreach (byte[] invalid in new[] {
                Field(2, 1, new byte[3]), Field(2, 3, new byte[] { 2 }), Field(2, 4, new byte[] { 0xff }),
                Field(2, 255, I32(0)), Field(2, 6, I32(-1)), Field(2, 6, I32(1)),
                Field(2, 6, Join(I32(0), I64(0))), Field(2, 4, new byte[SaveTlv.MaxStringBytes + 1]),
                new byte[] { 2,0,1,255,255,255,255 } })
                Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(invalid));
        }

        [Test]
        public void StringCollectionAndTotalBudgetsAtLimitAndOver()
        {
            var data = new HuntingModuleData { Name = new string('x', SaveTlv.MaxStringBytes) };
            Assert.That(this.hunting.Decode(this.hunting.Encode(data)).Name.Length, Is.EqualTo(SaveTlv.MaxStringBytes));
            data.Name += "x";
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Encode(data));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(3, 4, new byte[SaveTlv.MaxStringBytes + 1])));
            data.Name = "";
            data.First = List(SaveTlv.MaxCollectionCount);
            data.Second = List(SaveTlv.MaxCollectionCount);
            data.Third = List(SaveTlv.MaxCollectionCount);
            data.Fourth = List(SaveTlv.MaxCollectionCount);
            Assert.That(this.hunting.Decode(this.hunting.Encode(data)).Fourth.Count, Is.EqualTo(SaveTlv.MaxCollectionCount));
            data.Fifth.Add(0);
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Encode(data));
            byte[] fullList = ListBytes(SaveTlv.MaxCollectionCount);
            byte[] atLimit = Join(Field(5, 6, fullList), Field(7, 6, fullList), Field(9, 6, fullList), Field(11, 6, fullList));
            Assert.That(this.hunting.Decode(atLimit).Fourth.Count, Is.EqualTo(SaveTlv.MaxCollectionCount));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Join(atLimit, Field(13, 6, ListBytes(1)))));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(5, 6, ListBytes(SaveTlv.MaxCollectionCount + 1))));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Encode(new HuntingModuleData { First = List(SaveTlv.MaxCollectionCount + 1) }));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(5, 6, I32(-1))));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(5, 6, Join(I32(0), I64(0)))));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(5, 6, I32(1))));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(Field(5, 6, new byte[3])));
            byte[] retiredOver = Join(Field(2, 6, fullList), Field(4, 6, fullList), Field(6, 6, fullList), Field(8, 6, fullList), Field(9, 6, ListBytes(1)));
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Decode(retiredOver));
        }

        private static void Scan(byte[] payload)
        {
            var reader = new SaveTlvReader(payload, "test");
            int last = 0, fields = 0;
            while (reader.Position < reader.Length)
            {
                int tag = reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind kind, out int end);
                reader.Skip(kind, end, tag);
            }
        }

        [Test]
        public void PayloadAndFieldBudgetsIndependentAtLimitAndOver()
        {
            var writer = new SaveTlvWriter("test");
            string full = new string('x', SaveTlv.MaxStringBytes);
            for (int tag = 1; tag <= 63; tag++) writer.WriteUtf8(tag, full);
            int remaining = SaveTlv.MaxPayloadBytes - 63 * (SaveTlv.MaxStringBytes + 7) - 7;
            writer.WriteUtf8(64, new string('x', remaining));
            byte[] payload = writer.ToArray();
            Assert.That(payload.Length, Is.EqualTo(SaveTlv.MaxPayloadBytes));
            Assert.DoesNotThrow(() => Scan(payload));
            Assert.Throws<PlayerDocumentDataException>(() => writer.WriteBool(65, true));
            Assert.Throws<PlayerDocumentDataException>(() => new SaveTlvReader(new byte[SaveTlv.MaxPayloadBytes + 1], "test"));
            writer = new SaveTlvWriter("test");
            for (int tag = 1; tag <= SaveTlv.MaxFieldsPerObject; tag++) writer.WriteI32(tag, 0);
            payload = writer.ToArray();
            Assert.DoesNotThrow(() => Scan(payload));
            Assert.Throws<PlayerDocumentDataException>(() => writer.WriteI32(129, 0));
            Assert.Throws<PlayerDocumentDataException>(() => Scan(Join(payload, Field(129, 1, I32(0)))));
            Assert.DoesNotThrow(() => SaveTlv.CheckDepth("test", 8));
            Assert.Throws<PlayerDocumentDataException>(() => SaveTlv.CheckDepth("test", 9));
            Assert.Throws<ArgumentNullException>(() => this.rank.Decode(null));
            Assert.Throws<ArgumentNullException>(() => this.rank.Encode(null));
        }

        [Test]
        public void EncodingAndDecodingDoNotNotifyOrReuseSourceContainers()
        {
            var source = new HuntingModuleData { First = new ObservableList<long> { 1, 1, 2 } };
            int oldNotifications = 0, newNotifications = 0;
            source.First.AddDataChangedListener(() => oldNotifications++);
            HuntingModuleData decoded = this.hunting.Decode(this.hunting.Encode(source));
            Assert.That(oldNotifications, Is.Zero);
            Assert.That(decoded.First, Is.Not.SameAs(source.First));
            decoded.First.AddDataChangedListener(() => newNotifications++);
            decoded.First.Add(9);
            Assert.That(newNotifications, Is.EqualTo(1));
            Assert.That(oldNotifications, Is.Zero);
            source.Name = "\ud800";
            Assert.Throws<PlayerDocumentDataException>(() => this.hunting.Encode(source));
            Assert.That(oldNotifications, Is.Zero);
        }

        [Test]
        public void ValidHeaderWithMalformedPayloadFaultsWithoutFallbackOrWrites()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            int moduleId = (int)GameModuleEnum.Rank;
            // Invalid enum value inside valid 8-byte header must fault without fallback or writes.
            byte[] original = LocalSaveFileIO.WrapDocument(moduleId, Field(1, 5, I32(99)));
            local.Seed(moduleId, original);
            using var store = new ET.PlayerDataStore(
                new[] { PlayerDataModuleRegistration.Create(this.rank) },
                local.SaveDirectory);
            local.AttachStore(store);
            PlayerDataLoadResult result = store.Load();
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FailedModuleId, Is.EqualTo(moduleId));
            Assert.That(result.Stage, Is.EqualTo("decode"));
            Assert.That(store.IsLoaded, Is.False);
            Assert.That(store.TryGetDocumentData<RankModuleData>(moduleId, out _), Is.False);
            Assert.That(local.WriteCount, Is.Zero);
            Assert.That(local.GetRaw(moduleId), Is.EqualTo(original));
        }

        [Test]
        public void ValidHeaderWithUnknownTagLoadsCleanlyBySkippingUnknownField()
        {
            using TempSaveDirectory local = new TempSaveDirectory();
            int moduleId = (int)GameModuleEnum.Rank;
            byte[] original = LocalSaveFileIO.WrapDocument(moduleId, Join(Field(2, 1, I32(77)), Field(4, 1, I32(0))));
            local.Seed(moduleId, original);
            using var store = new ET.PlayerDataStore(
                new[] { PlayerDataModuleRegistration.Create(this.rank) },
                local.SaveDirectory);
            local.AttachStore(store);
            PlayerDataLoadResult result = store.Load();
            Assert.That(result.Succeeded, Is.True, result.ErrorMessage);
            Assert.That(store.TryGetDocumentData(moduleId, out RankModuleData loaded), Is.True);
            Assert.That(loaded.BestRank, Is.EqualTo(77));
            Assert.That(local.WriteCount, Is.Zero);
        }

        private static byte[] SizedUtf8(string text)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(text);
            return Join(I32(utf8.Length), utf8);
        }

        private sealed class NullKeyDictionary : IDictionary<string, int>
        {
            private readonly List<KeyValuePair<string, int>> items;
            public NullKeyDictionary(params (string Key, int Value)[] entries)
            {
                this.items = entries.Select(e => new KeyValuePair<string, int>(e.Key, e.Value)).ToList();
            }
            public int Count => this.items.Count;
            public bool IsReadOnly => true;
            public ICollection<string> Keys => this.items.Select(i => i.Key).ToList();
            public ICollection<int> Values => this.items.Select(i => i.Value).ToList();
            public int this[string key] { get => this.items.First(i => i.Key == key).Value; set => throw new NotSupportedException(); }
            public void Add(string key, int value) => throw new NotSupportedException();
            public void Add(KeyValuePair<string, int> item) => throw new NotSupportedException();
            public void Clear() => throw new NotSupportedException();
            public bool Contains(KeyValuePair<string, int> item) => this.items.Contains(item);
            public bool ContainsKey(string key) => this.items.Any(i => i.Key == key);
            public void CopyTo(KeyValuePair<string, int>[] array, int arrayIndex) => this.items.CopyTo(array, arrayIndex);
            public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => this.items.GetEnumerator();
            public bool Remove(string key) => throw new NotSupportedException();
            public bool Remove(KeyValuePair<string, int> item) => throw new NotSupportedException();
            public bool TryGetValue(string key, out int value) { value = 0; return false; }
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.items.GetEnumerator();
        }

        [Test]
        public void IntList_RoundTripEmptyNullTruncationAndSkipForwardCompat()
        {
            var writer = new SaveTlvWriter("test");
            var expected = new List<int> { int.MinValue, -1, 0, 1, 42, int.MaxValue };
            writer.WriteIntList(1, expected);
            writer.WriteIntList(2, new List<int>());
            writer.WriteIntList(3, null);
            byte[] payload = writer.ToArray();

            var reader = new SaveTlvReader(payload, "test");
            int last = 0, fields = 0;
            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k1, out int e1), Is.EqualTo(1));
            Assert.That(k1, Is.EqualTo(SaveKind.IntList));
            Assert.That(reader.ReadIntList(e1, 1), Is.EqualTo(expected));

            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k2, out int e2), Is.EqualTo(2));
            Assert.That(k2, Is.EqualTo(SaveKind.IntList));
            Assert.That(reader.ReadIntList(e2, 2), Is.Empty);

            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k3, out int e3), Is.EqualTo(3));
            Assert.That(k3, Is.EqualTo(SaveKind.IntList));
            Assert.That(reader.ReadIntList(e3, 3), Is.Empty);
            Assert.That(reader.Position, Is.EqualTo(reader.Length));

            // Skip valid unknown IntList cleanly
            Assert.DoesNotThrow(() => Scan(payload));
            RankModuleData forward = this.rank.Decode(Join(Field(2, 1, I32(88)), Field(9, (byte)SaveKind.IntList, Join(I32(2), I32(-5), I32(7)))));
            Assert.That(forward.BestRank, Is.EqualTo(88));
            Assert.That(this.rank.Encode(forward), Is.EqualTo(this.rank.Encode(new RankModuleData { BestRank = 88 })));

            // Truncated / malformed payloads must throw both on ReadIntList and on Skip
            byte[][] malformed =
            {
                Field(1, (byte)SaveKind.IntList, new byte[3]),
                Field(1, (byte)SaveKind.IntList, Join(I32(2), I32(1))),
                Field(1, (byte)SaveKind.IntList, Join(I32(1), I32(1), new byte[] { 0 })),
                Field(1, (byte)SaveKind.IntList, Join(I32(0), I32(99))),
                Field(1, (byte)SaveKind.IntList, I32(-1)),
            };
            foreach (byte[] bad in malformed)
            {
                Assert.Throws<PlayerDocumentDataException>(() =>
                {
                    var r = new SaveTlvReader(bad, "test");
                    int l = 0, f = 0;
                    int t = r.ReadHeader(r.Length, 1, ref l, ref f, out _, out int end);
                    r.ReadIntList(end, t);
                });
                Assert.Throws<PlayerDocumentDataException>(() => Scan(bad));
            }
        }

        [Test]
        public void StringList_RoundTripEmptyNullItemRejectionTruncationAndSkipForwardCompat()
        {
            var writer = new SaveTlvWriter("test");
            var expected = new List<string> { "", "hello", "中文\U0001F680", "end" };
            writer.WriteStringList(1, expected);
            writer.WriteStringList(2, new List<string>());
            writer.WriteStringList(3, null);
            byte[] payload = writer.ToArray();

            var reader = new SaveTlvReader(payload, "test");
            int last = 0, fields = 0;
            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k1, out int e1), Is.EqualTo(1));
            Assert.That(k1, Is.EqualTo(SaveKind.StringList));
            Assert.That(reader.ReadStringList(e1, 1), Is.EqualTo(expected));

            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k2, out int e2), Is.EqualTo(2));
            Assert.That(k2, Is.EqualTo(SaveKind.StringList));
            Assert.That(reader.ReadStringList(e2, 2), Is.Empty);

            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k3, out int e3), Is.EqualTo(3));
            Assert.That(k3, Is.EqualTo(SaveKind.StringList));
            Assert.That(reader.ReadStringList(e3, 3), Is.Empty);
            Assert.That(reader.Position, Is.EqualTo(reader.Length));

            // Null element or invalid UTF-16 element must throw
            Assert.Throws<PlayerDocumentDataException>(() => new SaveTlvWriter("test").WriteStringList(1, new List<string> { "ok", null }));
            Assert.Throws<PlayerDocumentDataException>(() => new SaveTlvWriter("test").WriteStringList(1, new List<string> { "\ud800" }));

            // Skip valid unknown StringList cleanly
            Assert.DoesNotThrow(() => Scan(payload));
            RankModuleData forward = this.rank.Decode(Join(Field(2, 1, I32(55)), Field(9, (byte)SaveKind.StringList, Join(I32(2), SizedUtf8("a"), SizedUtf8("中文")))));
            Assert.That(forward.BestRank, Is.EqualTo(55));
            Assert.That(this.rank.Encode(forward), Is.EqualTo(this.rank.Encode(new RankModuleData { BestRank = 55 })));

            // Malformed / truncated payloads must throw both on ReadStringList and on Skip
            byte[][] malformed =
            {
                Field(1, (byte)SaveKind.StringList, new byte[3]),
                Field(1, (byte)SaveKind.StringList, I32(1)),
                Field(1, (byte)SaveKind.StringList, Join(I32(1), I32(5), new byte[] { 65, 66 })),
                Field(1, (byte)SaveKind.StringList, Join(I32(1), SizedUtf8("ok"), new byte[] { 0 })),
                Field(1, (byte)SaveKind.StringList, Join(I32(1), I32(2), new byte[] { 0xc0, 0xaf })),
                Field(1, (byte)SaveKind.StringList, Join(I32(1), I32(SaveTlv.MaxStringBytes + 1))),
            };
            foreach (byte[] bad in malformed)
            {
                Assert.Throws<PlayerDocumentDataException>(() =>
                {
                    var r = new SaveTlvReader(bad, "test");
                    int l = 0, f = 0;
                    int t = r.ReadHeader(r.Length, 1, ref l, ref f, out _, out int end);
                    r.ReadStringList(end, t);
                });
                Assert.Throws<PlayerDocumentDataException>(() => Scan(bad));
            }
        }

        [Test]
        public void StringIntMap_RoundTripEmptyNullKeyRejectionTruncationAndSkipForwardCompat()
        {
            var writer = new SaveTlvWriter("test");
            var expected = new Dictionary<string, int>
            {
                ["z"] = -1,
                [""] = 0,
                ["中文\U0001F680"] = int.MaxValue,
                ["A"] = int.MinValue,
            };
            writer.WriteStringIntMap(1, expected);
            writer.WriteStringIntMap(2, new Dictionary<string, int>());
            writer.WriteStringIntMap(3, null);
            byte[] payload = writer.ToArray();

            var reader = new SaveTlvReader(payload, "test");
            int last = 0, fields = 0;
            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k1, out int e1), Is.EqualTo(1));
            Assert.That(k1, Is.EqualTo(SaveKind.StringIntMap));
            Assert.That(reader.ReadStringIntMap(e1, 1), Is.EquivalentTo(expected));

            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k2, out int e2), Is.EqualTo(2));
            Assert.That(k2, Is.EqualTo(SaveKind.StringIntMap));
            Assert.That(reader.ReadStringIntMap(e2, 2), Is.Empty);

            Assert.That(reader.ReadHeader(reader.Length, 1, ref last, ref fields, out SaveKind k3, out int e3), Is.EqualTo(3));
            Assert.That(k3, Is.EqualTo(SaveKind.StringIntMap));
            Assert.That(reader.ReadStringIntMap(e3, 3), Is.Empty);
            Assert.That(reader.Position, Is.EqualTo(reader.Length));

            // Null key or invalid UTF-16 key must throw
            Assert.Throws<PlayerDocumentDataException>(() => new SaveTlvWriter("test").WriteStringIntMap(1, new NullKeyDictionary(("ok", 1), (null, 2))));
            Assert.Throws<PlayerDocumentDataException>(() => new SaveTlvWriter("test").WriteStringIntMap(1, new Dictionary<string, int> { ["\ud800"] = 1 }));

            // Skip valid unknown StringIntMap cleanly
            Assert.DoesNotThrow(() => Scan(payload));
            RankModuleData forward = this.rank.Decode(Join(
                Field(2, 1, I32(66)),
                Field(9, (byte)SaveKind.StringIntMap, Join(I32(2), SizedUtf8("a"), I32(10), SizedUtf8("b"), I32(-2)))));
            Assert.That(forward.BestRank, Is.EqualTo(66));
            Assert.That(this.rank.Encode(forward), Is.EqualTo(this.rank.Encode(new RankModuleData { BestRank = 66 })));

            // Truncated / malformed payloads must throw on ReadStringIntMap and Skip
            byte[][] malformedReadAndSkip =
            {
                Field(1, (byte)SaveKind.StringIntMap, new byte[3]),
                Field(1, (byte)SaveKind.StringIntMap, I32(1)),
                Field(1, (byte)SaveKind.StringIntMap, Join(I32(1), SizedUtf8("k"), new byte[3])),
                Field(1, (byte)SaveKind.StringIntMap, Join(I32(1), SizedUtf8("k"), I32(1), new byte[] { 0 })),
                Field(1, (byte)SaveKind.StringIntMap, Join(I32(1), I32(2), new byte[] { 0xc0, 0xaf }, I32(1))),
            };
            foreach (byte[] bad in malformedReadAndSkip)
            {
                Assert.Throws<PlayerDocumentDataException>(() =>
                {
                    var r = new SaveTlvReader(bad, "test");
                    int l = 0, f = 0;
                    int t = r.ReadHeader(r.Length, 1, ref l, ref f, out _, out int end);
                    r.ReadStringIntMap(end, t);
                });
                Assert.Throws<PlayerDocumentDataException>(() => Scan(bad));
            }

            // Unsorted or duplicate keys rejected on ReadStringIntMap
            byte[][] badKeyOrder =
            {
                Field(1, (byte)SaveKind.StringIntMap, Join(I32(2), SizedUtf8("b"), I32(1), SizedUtf8("a"), I32(2))),
                Field(1, (byte)SaveKind.StringIntMap, Join(I32(2), SizedUtf8("a"), I32(1), SizedUtf8("a"), I32(2))),
            };
            foreach (byte[] bad in badKeyOrder)
            {
                Assert.Throws<PlayerDocumentDataException>(() =>
                {
                    var r = new SaveTlvReader(bad, "test");
                    int l = 0, f = 0;
                    int t = r.ReadHeader(r.Length, 1, ref l, ref f, out _, out int end);
                    r.ReadStringIntMap(end, t);
                });
            }
        }
    }
}
