using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    public class Stage3AModuleData
    {
        [EventModuleData(isPrivateSet: false)]
        public int Count;

        [NoEventModuleData(isPrivateSet: false)]
        public int PlainCount;

        [EventModuleData(generateEvent: false, isPrivateSet: false)]
        public int SilentScalar;

        [ListModuleData(isPrivateGet: false)]
        public ObservableList<int> Items = new ObservableList<int> { 3, 1, 2 };

        [DictionaryModuleData(isPrivateGet: false)]
        public ObservableDictionary<int, int> Map = new ObservableDictionary<int, int> { { 1, 10 }, { 2, 20 } };

        [ListModuleData(generateEvent: false, isPrivateGet: false)]
        public ObservableList<int> SilentItems = new ObservableList<int>();
    }

    [GameModule((int)GameModuleEnum.Backpack, 1)]
    [GetSetDataClass(typeof(Stage3AModuleData))]
    public partial class Stage3AModule
    {
        private Stage3AModuleData data;

        public void SetCountEventDisabled(bool disabled)
        {
            this.unEventCount = disabled;
        }
    }

    internal sealed class RecordingPlayerDataStore : IPlayerDataStore
    {
        public readonly List<int> DirtyModules = new List<int>();

        public int DirtyCount => this.DirtyModules.Count;

        public bool TryGetDocumentData<TData>(int moduleId, out TData data)
        {
            data = default;
            return false;
        }

        public bool IsNew(int moduleId)
        {
            return false;
        }

        public void MarkDirty(int moduleId)
        {
            this.DirtyModules.Add(moduleId);
        }
    }

    [Category("Code")]
    public class Stage3AObservableCollectionTests
    {
        [Test]
        public void ObservableList_RealMutations_TriggerDataChanged()
        {
            ObservableList<int> list = new ObservableList<int> { 1, 2 };
            int changed = 0;
            UnRegister handle = list.AddDataChangedListener(() => changed++);

            list.Add(3);
            Assert.That(changed, Is.EqualTo(1));

            list.Insert(0, 0);
            Assert.That(changed, Is.EqualTo(2));

            list.Remove(3);
            Assert.That(changed, Is.EqualTo(3));

            list.RemoveAt(0);
            Assert.That(changed, Is.EqualTo(4));

            int oldSecond = list[1];
            list[1] = oldSecond + 10;
            Assert.That(changed, Is.EqualTo(5));

            list[1] = list[1];
            Assert.That(changed, Is.EqualTo(5));

            list.AddRange(new[] { 5, 6 });
            Assert.That(changed, Is.EqualTo(7));

            list.Clear();
            Assert.That(changed, Is.EqualTo(8));

            list.Clear();
            Assert.That(changed, Is.EqualTo(8));

            list.Add(4);
            list.Add(1);
            int beforeSort = changed;
            list.Sort();
            Assert.That(changed, Is.EqualTo(beforeSort + 1));

            list.Sort();
            Assert.That(changed, Is.EqualTo(beforeSort + 1));

            handle.Invoke();
        }

        [Test]
        public void ObservableList_ReplayAndNonMutations_DoNotTriggerDataChanged()
        {
            ObservableList<int> list = new ObservableList<int> { 1 };
            int changed = 0;
            list.AddDataChangedListener(() => changed++);
            int uiEvents = 0;
            list.AddListener((type, item, index) => uiEvents++);

            Assert.That(changed, Is.EqualTo(0));
            Assert.That(uiEvents, Is.EqualTo(1));

            ((ET.IObservable)list).ForceTrigger();
            Assert.That(changed, Is.EqualTo(0));

            ((IObservable)list).InitRawValueWithoutCb(new List<int> { 9 });
            Assert.That(changed, Is.EqualTo(0));

            ((ET.IObservable<List<int>>)list).TValue = new List<int> { 7 };
            Assert.That(changed, Is.EqualTo(0));
        }

        [Test]
        public void ObservableList_DataChangedFollowsExistingUiEventAndUnRegisterIsPrecise()
        {
            ObservableList<int> list = new ObservableList<int>();
            List<string> log = new List<string>();
            UnRegister uiHandle = list.AddListenerWithoutCall((type, item, index) => log.Add("ui"));
            UnRegister first = list.AddDataChangedListener(() => log.Add("data1"));
            UnRegister second = list.AddDataChangedListener(() => log.Add("data2"));

            list.Add(1);
            Assert.That(log, Is.EqualTo(new[] { "ui", "data1", "data2" }));

            log.Clear();
            first.Invoke();
            first.Invoke();
            list.Add(2);
            Assert.That(log, Is.EqualTo(new[] { "ui", "data2" }));

            bool invoked = false;
            UnRegister selfRemoving = default;
            selfRemoving = list.AddDataChangedListener(() =>
            {
                invoked = true;
                selfRemoving.Invoke();
            });
            Assert.DoesNotThrow(() => list.Add(3));
            Assert.That(invoked, Is.True);

            log.Clear();
            list.Add(4);
            Assert.That(log, Does.Not.Contain("data1"));
            Assert.That(log, Is.EqualTo(new[] { "ui", "data2" }));

            second.Invoke();
            uiHandle.Invoke();
        }

        [Test]
        public void ObservableDictionary_RealMutations_TriggerDataChanged()
        {
            ObservableDictionary<int, int> map = new ObservableDictionary<int, int> { { 1, 10 } };
            int changed = 0;
            UnRegister handle = map.AddDataChangedListener(() => changed++);

            map.Add(2, 20);
            Assert.That(changed, Is.EqualTo(1));

            map[1] = 11;
            Assert.That(changed, Is.EqualTo(2));

            map[1] = 11;
            Assert.That(changed, Is.EqualTo(2));

            map[3] = 30;
            Assert.That(changed, Is.EqualTo(3));

            map.Remove(2);
            Assert.That(changed, Is.EqualTo(4));

            map.Remove(999);
            Assert.That(changed, Is.EqualTo(4));

            map.AddRange(new Dictionary<int, int> { { 4, 40 }, { 5, 50 } });
            Assert.That(changed, Is.EqualTo(5));

            map.Clear();
            Assert.That(changed, Is.EqualTo(6));

            map.Clear();
            Assert.That(changed, Is.EqualTo(6));

            handle.Invoke();
        }

        [Test]
        public void ObservableDictionary_ReplayAndNonMutations_DoNotTriggerDataChanged()
        {
            ObservableDictionary<int, int> map = new ObservableDictionary<int, int> { { 1, 10 } };
            int changed = 0;
            map.AddDataChangedListener(() => changed++);
            int uiEvents = 0;
            map.AddListener((type, newItem, oldItem) => uiEvents++);

            Assert.That(changed, Is.EqualTo(0));
            Assert.That(uiEvents, Is.EqualTo(1));

            ((ET.IObservable)map).ForceTrigger();
            Assert.That(changed, Is.EqualTo(0));

            ((IObservable)map).InitRawValueWithoutCb(new Dictionary<int, int> { { 2, 20 } });
            Assert.That(changed, Is.EqualTo(0));

            ((ET.IObservable<Dictionary<int, int>>)map).TValue = new Dictionary<int, int> { { 3, 30 } };
            Assert.That(changed, Is.EqualTo(0));
        }

        [Test]
        public void ObservableDictionary_DataChangedFollowsExistingUiEventAndUnRegisterIsPrecise()
        {
            ObservableDictionary<int, int> map = new ObservableDictionary<int, int>();
            List<string> log = new List<string>();
            UnRegister uiHandle = map.AddListenerWithoutCall(dict => log.Add("ui"));
            UnRegister first = map.AddDataChangedListener(() => log.Add("data1"));
            UnRegister second = map.AddDataChangedListener(() => log.Add("data2"));

            map.Add(1, 10);
            Assert.That(log, Is.EqualTo(new[] { "ui", "data1", "data2" }));

            log.Clear();
            first.Invoke();
            first.Invoke();
            map.Add(2, 20);
            Assert.That(log, Is.EqualTo(new[] { "ui", "data2" }));

            second.Invoke();
            uiHandle.Invoke();
        }

        [Test]
        public void ObservableProperty_UnRegisterIsInspectable()
        {
            ObservableProperty<int> property = ObservableProperty<int>.Create(1);
            int calls = 0;
            UnRegister handle = property.AddListener(value => calls++);
            Assert.That(calls, Is.EqualTo(1));
            property.Value = 2;
            Assert.That(calls, Is.EqualTo(2));
            handle.Invoke();
            property.Value = 3;
            Assert.That(calls, Is.EqualTo(2));
        }
    }

    [Category("Code")]
    public class Stage3AModuleDataWatcherTests
    {
        [Test]
        public void AddWatch_UnRegister_IsPreciseAndIdempotent_EvenInReverseOrder()
        {
            ModuleDataWatcherComponent component = new ModuleDataWatcherComponent();
            int calls = 0;
            Action<Scene, ModuleDataChange<int>> handler = (_, _) => calls++;
            Scene scene = new Scene { SceneType = SceneType.Main };
            ModuleDataChange<int> change = new ModuleDataChange<int>(123, 0, 1);

            UnRegister first = component.AddWatch(123, SceneType.Main, handler);
            UnRegister second = component.AddWatch(123, SceneType.Main, handler);

            second.Invoke();
            second.Invoke();
            component.Run(scene, change);
            Assert.That(calls, Is.EqualTo(1));

            first.Invoke();
            first.Invoke();
            component.Run(scene, change);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Run_UnregisterAndReregisterDuringDispatch_DoesNotThrowAndRespectsSnapshot()
        {
            ModuleDataWatcherComponent component = new ModuleDataWatcherComponent();
            Scene scene = new Scene { SceneType = SceneType.Main };
            ModuleDataChange<int> change = new ModuleDataChange<int>(456, 0, 1);

            int firstCalls = 0;
            int secondCalls = 0;
            int thirdCalls = 0;
            UnRegister secondHandle = default;
            bool registeredThird = false;

            component.AddWatch<int>(456, SceneType.Main, (_, _) =>
            {
                firstCalls++;
                secondHandle.Invoke();
                if (!registeredThird)
                {
                    registeredThird = true;
                    component.AddWatch<int>(456, SceneType.Main, (_, _) => thirdCalls++);
                }
            });

            secondHandle = component.AddWatch<int>(456, SceneType.Main, (_, _) => secondCalls++);

            Assert.DoesNotThrow(() => component.Run(scene, change));
            Assert.That(firstCalls, Is.EqualTo(1));
            Assert.That(secondCalls, Is.EqualTo(0));
            Assert.That(thirdCalls, Is.EqualTo(0));

            Assert.DoesNotThrow(() => component.Run(scene, change));
            Assert.That(firstCalls, Is.EqualTo(2));
            Assert.That(secondCalls, Is.EqualTo(0));
            Assert.That(thirdCalls, Is.EqualTo(1));
        }

        [Test]
        public void Run_TypeMismatchAndSceneFilter_SkipsSafelyWithoutThrowing()
        {
            ModuleDataWatcherComponent component = new ModuleDataWatcherComponent();
            int intCalls = 0;
            component.AddWatch<int>(789, SceneType.Main, (_, _) => intCalls++);

            Assert.DoesNotThrow(() => component.Run(new Scene { SceneType = SceneType.Battle }, new ModuleDataChange<int>(789, 0, 1)));
            Assert.That(intCalls, Is.EqualTo(0));

            Assert.DoesNotThrow(() => component.Run(new Scene { SceneType = SceneType.Main }, new ModuleDataChange<bool>(789, false, true)));
            Assert.That(intCalls, Is.EqualTo(0));

            component.Run(new Scene { SceneType = SceneType.Main }, new ModuleDataChange<int>(789, 0, 1));
            Assert.That(intCalls, Is.EqualTo(1));
        }
    }

    [Category("Code")]
    public class Stage3AGeneratorTests
    {
        [Test]
        public void BindData_ExistingCollectionsAndRepeatedPostData_DoNotMarkDirty()
        {
            Stage3AModule module = new Stage3AModule();
            Stage3AModuleData data = new Stage3AModuleData();
            RecordingPlayerDataStore store = new RecordingPlayerDataStore();

            module.BindData(data, store);
            module.PostData();
            module.PostData();

            Assert.That(store.DirtyCount, Is.EqualTo(0));
            Assert.That(module.Items.Count, Is.EqualTo(3));
            Assert.That(module.Map.Count, Is.EqualTo(2));
        }

        [Test]
        public void ScalarNoEventAndDisabledEvent_SetDirtyOnlyOnRealChanges()
        {
            Stage3AModule module = new Stage3AModule();
            Stage3AModuleData data = new Stage3AModuleData();
            RecordingPlayerDataStore store = new RecordingPlayerDataStore();

            module.BindData(data, store);

            module.Count = 5;
            Assert.That(store.DirtyCount, Is.EqualTo(1));
            Assert.That(store.DirtyModules[0], Is.EqualTo((int)GameModuleEnum.Backpack));

            module.Count = 5;
            Assert.That(store.DirtyCount, Is.EqualTo(1));

            module.PlainCount = 7;
            Assert.That(store.DirtyCount, Is.EqualTo(2));
            module.PlainCount = 7;
            Assert.That(store.DirtyCount, Is.EqualTo(2));

            module.SilentScalar = 9;
            Assert.That(store.DirtyCount, Is.EqualTo(3));
            module.SilentScalar = 9;
            Assert.That(store.DirtyCount, Is.EqualTo(3));

            module.SetCountEventDisabled(true);
            module.Count = 6;
            Assert.That(store.DirtyCount, Is.EqualTo(4));

            module.MarkDirty();
            Assert.That(store.DirtyCount, Is.EqualTo(5));
        }

        [Test]
        public void ObservableCollections_Mutations_SetDirty()
        {
            Stage3AModule module = new Stage3AModule();
            Stage3AModuleData data = new Stage3AModuleData();
            RecordingPlayerDataStore store = new RecordingPlayerDataStore();

            module.BindData(data, store);

            module.Items.Add(4);
            Assert.That(store.DirtyCount, Is.EqualTo(1));

            module.Items.Remove(1);
            Assert.That(store.DirtyCount, Is.EqualTo(2));

            module.Items.Clear();
            Assert.That(store.DirtyCount, Is.EqualTo(3));

            module.Items.Add(5);
            module.Items.Add(2);
            module.Items.Sort();
            Assert.That(store.DirtyCount, Is.EqualTo(6));

            module.Map.Add(3, 30);
            Assert.That(store.DirtyCount, Is.EqualTo(7));

            module.Map[3] = 31;
            Assert.That(store.DirtyCount, Is.EqualTo(8));

            module.Map[3] = 31;
            Assert.That(store.DirtyCount, Is.EqualTo(8));

            module.Map.Remove(3);
            Assert.That(store.DirtyCount, Is.EqualTo(9));

            module.Map.Clear();
            Assert.That(store.DirtyCount, Is.EqualTo(10));

            module.SilentItems.Add(1);
            Assert.That(store.DirtyCount, Is.EqualTo(11));
        }

        [Test]
        public void UnbindData_StopsDirtyingOldStore_WithoutClearingExternalUiListener()
        {
            Stage3AModule module = new Stage3AModule();
            Stage3AModuleData data = new Stage3AModuleData();
            RecordingPlayerDataStore oldStore = new RecordingPlayerDataStore();

            module.BindData(data, oldStore);

            int uiEvents = 0;
            UnRegister uiHandle = data.Items.AddListener((type, item, index) => uiEvents++);
            int uiBefore = uiEvents;
            int dirtyBefore = oldStore.DirtyCount;

            module.UnbindData();

            data.Items.Add(99);
            Assert.That(oldStore.DirtyCount, Is.EqualTo(dirtyBefore));
            Assert.That(uiEvents, Is.GreaterThan(uiBefore));

            RecordingPlayerDataStore newStore = new RecordingPlayerDataStore();
            module.BindData(data, newStore);
            data.Items.Add(100);
            Assert.That(oldStore.DirtyCount, Is.EqualTo(dirtyBefore));
            Assert.That(newStore.DirtyCount, Is.EqualTo(1));

            uiHandle.Invoke();
        }

        [Test]
        public void GeneratedCode_HasModuleIdAndNoPreferences()
        {
            string generatedPath = typeof(Stage3AGeneratorTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(a => a.Key == "CompilerGeneratedFilesOutputPath").Value;
            string[] files = Directory.GetFiles(generatedPath, "*.g.cs", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".GetSetDataClass.g.cs", StringComparison.Ordinal)
                    || path.EndsWith("ET.ModuleDataEvents.g.cs", StringComparison.Ordinal))
                .ToArray();

            Assert.That(files.Length, Is.GreaterThan(0), "Generated source files were not emitted.");
            foreach (string file in files)
            {
                Assert.That(File.ReadAllText(file).Contains("Preferences"), Is.False, file);
            }

            string moduleFile = files.Single(path => path.EndsWith("Stage3AModule.GetSetDataClass.g.cs", StringComparison.Ordinal));
            string generated = File.ReadAllText(moduleFile);
            Assert.That(generated, Does.Contain("private const int ModuleId = 4;"));
            Assert.That(generated, Does.Contain("BindData("));
            Assert.That(generated, Does.Contain("UnbindData()"));
            Assert.That(generated, Does.Contain("MarkDirty()"));
            Assert.That(generated, Does.Contain("store.MarkDirty(ModuleId)"));
        }

        [Test]
        public void GameModuleAttribute_AndIModule_UseCodecTypeAndPlayerDataStore()
        {
            GameModuleAttribute defaultAttribute = new GameModuleAttribute(4, 2);
            Assert.That(defaultAttribute.ModuleID, Is.EqualTo(4));
            Assert.That(defaultAttribute.Sort, Is.EqualTo(2));
            Assert.That(defaultAttribute.CodecType, Is.Null);

            GameModuleAttribute codecAttribute = new GameModuleAttribute(4, 2, typeof(BackpackModuleDocumentCodec));
            Assert.That(codecAttribute.CodecType, Is.EqualTo(typeof(BackpackModuleDocumentCodec)));

            MethodInfo initData = typeof(IModule).GetMethod("InitData");
            Assert.That(initData.ReturnType, Is.EqualTo(typeof(ETTask<bool>)));
            ParameterInfo[] parameters = initData.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(1));
            Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(IPlayerDataStore)));

            GameModuleAttribute applied = typeof(Stage3AModule).GetCustomAttribute<GameModuleAttribute>();
            Assert.That(applied.ModuleID, Is.EqualTo((int)GameModuleEnum.Backpack));
            Assert.That(applied.Sort, Is.EqualTo(1));
            Assert.That(applied.CodecType, Is.Null);
        }
    }
}
