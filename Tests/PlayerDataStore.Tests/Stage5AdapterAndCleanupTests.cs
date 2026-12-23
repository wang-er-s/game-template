using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ET;
using NUnit.Framework;

namespace PlayerDataStore.Tests
{
    [TestFixture]
    [Category("Code")]
    public sealed class Stage5AdapterAndCleanupTests
    {
        private string tempRoot;

        [SetUp]
        public void SetUp()
        {
            this.tempRoot = Path.Combine(Path.GetTempPath(), "UnityTemplate_Stage5_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(this.tempRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(this.tempRoot) && Directory.Exists(this.tempRoot))
            {
                Directory.Delete(this.tempRoot, true);
            }
        }

        [Test]
        public void Stage5_StoragePaths_UseFixedLocalPlayerDirectoryWithBinExtension()
        {
            string savesDir = PersistenceStoragePaths.SavesDirectory(this.tempRoot);
            string localDir = PersistenceStoragePaths.LocalPlayerSaveDirectory(this.tempRoot);
            string module0 = PersistenceStoragePaths.ModuleDocumentPath(this.tempRoot, 0);
            string module4 = PersistenceStoragePaths.ModuleDocumentPath(this.tempRoot, 4);

            Assert.That(savesDir, Is.EqualTo(Path.Combine(this.tempRoot, "saves")));
            Assert.That(localDir, Is.EqualTo(Path.Combine(savesDir, "player_local")));
            Assert.That(module0, Is.EqualTo(Path.Combine(localDir, "m_0.bin")));
            Assert.That(module4, Is.EqualTo(Path.Combine(localDir, "m_4.bin")));
        }

        [Test]
        public void Stage5_AsmdefsAndPlugins_RemoveEs3AndLegacyReferences()
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

            string gameAsmdefPath = Path.Combine(root, "Unity/Assets/Scripts/Game/Unity.Game.asmdef");
            Assert.That(File.Exists(gameAsmdefPath), Is.True, "Unity.Game.asmdef must exist");
            using (JsonDocument gameAsmdefDoc = JsonDocument.Parse(File.ReadAllText(gameAsmdefPath)))
            {
                Assert.That(gameAsmdefDoc.RootElement.GetProperty("name").GetString(), Is.EqualTo("Unity.Game"));
            }

            List<string> gameRefs = ReadAsmdefReferences(gameAsmdefPath);
            string[] removedRefs =
            {
                "ES3",
                "Unity.UOS.CloudSave.Runtime",
                "Unity.Passport.Login",
                "Unity.Passport.Feature",
                "Unity.Passport.Core",
                "Unity.UOS.Common",
                "com.bbirder.directattribute",
            };
            foreach (string removed in removedRefs)
            {
                Assert.That(gameRefs, Does.Not.Contain(removed), "Unity.Game must not reference " + removed);
            }
            foreach (string reference in gameRefs)
            {
                Assert.That(reference, Does.Not.StartWith("Unity.UOS."), "Unity.Game must not reference Unity.UOS.*");
                Assert.That(reference, Does.Not.StartWith("Unity.Passport."), "Unity.Game must not reference Unity.Passport.*");
            }

            string[] expectedGameRefs =
            {
                "Unity.Core",
                "MemoryPack",
                "com.bbbirder.directattribute",
                "CatJson",
                "YIUIFramework",
                "Unity.Loader",
                "YooAsset",
                "Unity.TextMeshPro",
                "DOTween.Modules",
                "DOTweenPro.Scripts",
            };
            foreach (string expected in expectedGameRefs)
            {
                Assert.That(gameRefs, Does.Contain(expected), "Unity.Game must reference " + expected);
            }

            List<string> gameConstraints = ReadAsmdefStringArray(gameAsmdefPath, "defineConstraints");
            Assert.That(gameConstraints, Is.Empty);

            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/Model")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/View")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Model.meta")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/View.meta")), Is.False);

            List<string> editorRefs = ReadAsmdefReferences(Path.Combine(root, "Unity/Assets/Scripts/Editor/Unity.Editor.asmdef"));
            Assert.That(editorRefs, Does.Contain("Unity.Game"));
            Assert.That(editorRefs, Does.Not.Contain("Unity.Model"));
            Assert.That(editorRefs, Does.Not.Contain("Unity.ModelView"));
            Assert.That(editorRefs, Does.Not.Contain("ES3"));

            List<string> coreRefs = ReadAsmdefReferences(Path.Combine(root, "Unity/Assets/Scripts/Core/Unity.Core.asmdef"));
            Assert.That(coreRefs, Does.Not.Contain("Unity.Game"));
            Assert.That(coreRefs, Does.Not.Contain("Unity.Model"));

            List<string> loaderRefs = ReadAsmdefReferences(Path.Combine(root, "Unity/Assets/Scripts/Loader/Unity.Loader.asmdef"));
            Assert.That(loaderRefs, Does.Not.Contain("ES3"));
            Assert.That(loaderRefs, Does.Not.Contain("Unity.Game"));
            Assert.That(loaderRefs, Does.Not.Contain("Unity.Model"));

            List<string> yiuiRefs = ReadAsmdefReferences(Path.Combine(root, "Unity/Assets/Plugins/YIUIFramework/YIUIFramework.asmdef"));
            Assert.That(yiuiRefs, Does.Not.Contain("Unity.Game"));
            Assert.That(yiuiRefs, Does.Not.Contain("Unity.Model"));

            string hybridClrSettings = File.ReadAllText(Path.Combine(root, "Unity/ProjectSettings/HybridCLRSettings.asset"));
            Assert.That(hybridClrSettings, Does.Contain("- Unity.Game"));
            Assert.That(hybridClrSettings, Does.Not.Contain("Unity.Model"));
            Assert.That(hybridClrSettings, Does.Not.Contain("Unity.ModelView"));
            Assert.That(hybridClrSettings, Does.Not.Contain("Unity.Hotfix"));
            Assert.That(hybridClrSettings, Does.Not.Contain("Unity.HotfixView"));

            string codeLoaderSource = File.ReadAllText(Path.Combine(root, "Unity/Assets/Scripts/Loader/CodeLoader.cs"));
            Assert.That(codeLoaderSource, Does.Contain("Unity.Game"));
            Assert.That(codeLoaderSource, Does.Not.Contain("Unity.Model"));

            string uiStaticHelperSource = File.ReadAllText(Path.Combine(root, "Unity/Assets/Plugins/YIUIFramework/Helper/UIStaticHelper.cs"));
            Assert.That(uiStaticHelperSource, Does.Contain("Assets/Scripts/Game/YIUIGen"));
            Assert.That(uiStaticHelperSource, Does.Contain("Assets/Scripts/Game/YIUIComponent"));
            Assert.That(uiStaticHelperSource, Does.Contain("Assets/Scripts/Game/YIUISystem"));
            Assert.That(uiStaticHelperSource, Does.Not.Contain("Assets/Scripts/View"));

            string analyzeAssemblySource = File.ReadAllText(Path.Combine(root, "Share/Analyzer/Config/AnalyzeAssembly.cs"));
            Assert.That(analyzeAssemblySource, Does.Contain("\"Unity.Game\""));
            Assert.That(analyzeAssemblySource, Does.Not.Contain("\"Unity.Model\""));
            Assert.That(analyzeAssemblySource, Does.Not.Contain("\"Unity.ModelView\""));
            Assert.That(analyzeAssemblySource, Does.Not.Contain("AllHotfix = Array.Empty<string>()"),
                "AnalyzeAssembly.AllHotfix must include UnityGame.");

            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Plugins/Easy Save 3")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Plugins/Easy Save 3.meta")), Is.False);
        }

        [Test]
        public void Stage5_LegacyPrefsAndEs3PersistenceFiles_AreRemoved()
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/Model")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/View")), Is.False);

            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Prefs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Module/Login/LoginHelper.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Server/Interface/IServerAccount.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/LocalServerAccount.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/PlayerDataLifecycleBridge.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/Es3DocumentStorage.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/PersistenceStoragePaths.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/Store/BinaryDocumentEnvelopeCodec.cs")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/Session")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Share/Module/TimeWheel/PersistenceRuntimeAdapters.cs")), Is.False);
            Assert.That(File.Exists(Path.Combine(root, "Unity/Assets/Scripts/Game/Persistence/PlayerDataInstaller.cs")), Is.False);
        }

        [Test]
        public void Stage5_MergedViewAndBridgeLegacyFiles_AreRemoved()
        {
            string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/Model")), Is.False);
            Assert.That(Directory.Exists(Path.Combine(root, "Unity/Assets/Scripts/View")), Is.False);

            string[] removedLegacyFiles =
            {
                "Unity/Assets/Scripts/Game/Unit/GameObjectComponent.cs",
                "Unity/Assets/Scripts/Game/Events/CreateGameObjectEvent.cs",
                "Unity/Assets/Scripts/Game/Unit/CreateGameObjectEventHandler.cs",
                "Unity/Assets/Scripts/Game/Share/Module/Unit/UnitEventType.cs",
                "Unity/Assets/Scripts/Game/Unit/ChangePosition_SyncGameObjectPos.cs",
                "Unity/Assets/Scripts/Game/Unit/ChangeRotation_SyncGameObjectRotation.cs",
                "Unity/Assets/Scripts/Game/Unit/ChangeScale_SyncGameObjectScale.cs",
                "Unity/Assets/Scripts/Game/Share/Demo/EntryEvent1_InitShare.cs",
                "Unity/Assets/Scripts/Game/EntryEvent3_InitClientModel.cs",
                "Unity/Assets/Scripts/Game/EntryEvent3_InitClientView.cs",
                "Unity/Assets/Scripts/Game/Scene/AfterSceneChanged_AddViewComponent.cs",
                "Unity/Assets/Scripts/Game/Scene/AfterSceneChangedView_Main.cs",
                "Unity/Assets/Scripts/Game/Scene/Wait_SceneChangeFinish.cs",
            };
            foreach (string relPath in removedLegacyFiles)
            {
                Assert.That(File.Exists(Path.Combine(root, relPath)), Is.False, "Legacy file should be removed: " + relPath);
            }
        }

        [Test]
        public void Stage5_DirectFileStore_SavesToLocalPlayerPathAndReloads()
        {
            string saveDir = PersistenceStoragePaths.LocalPlayerSaveDirectory(this.tempRoot);

            using (ET.PlayerDataStore store = new ET.PlayerDataStore(
                new[] { PlayerDataModuleRegistration.Create(new PlayerModuleDocumentCodec()) },
                saveDir))
            {
                PlayerDataLoadResult load = store.Load();
                Assert.That(load.Succeeded, Is.True, load.ErrorMessage);
                Assert.That(store.IsNew((int)GameModuleEnum.Player), Is.True);
                Assert.That(Directory.Exists(saveDir), Is.False);

                Assert.That(store.TryGetDocumentData((int)GameModuleEnum.Player, out PlayerModuleData data), Is.True);
                data.Name = "DirectFilePlayer";
                store.MarkDirty((int)GameModuleEnum.Player);
                Assert.That(store.FlushAll(), Is.True);
            }

            string expectedFile = PersistenceStoragePaths.ModuleDocumentPath(this.tempRoot, (int)GameModuleEnum.Player);
            Assert.That(File.Exists(expectedFile), Is.True);

            using (ET.PlayerDataStore reloaded = new ET.PlayerDataStore(
                new[] { PlayerDataModuleRegistration.Create(new PlayerModuleDocumentCodec()) },
                saveDir))
            {
                PlayerDataLoadResult load = reloaded.Load();
                Assert.That(load.Succeeded, Is.True, load.ErrorMessage);
                Assert.That(reloaded.IsNew((int)GameModuleEnum.Player), Is.False);
                Assert.That(reloaded.TryGetDocumentData((int)GameModuleEnum.Player, out PlayerModuleData data), Is.True);
                Assert.That(data.Name, Is.EqualTo("DirectFilePlayer"));
            }
        }

        [Test]
        public void Stage5_DirectFileStore_DetectsFileBlockingSavesDirectory()
        {
            string blockingFile = PersistenceStoragePaths.SavesDirectory(this.tempRoot);
            File.WriteAllText(blockingFile, "not-a-directory");

            string saveDir = PersistenceStoragePaths.LocalPlayerSaveDirectory(this.tempRoot);
            Assert.That(() => LocalSaveFileIO.EnsureDirectoryAccessible(saveDir), Throws.TypeOf<IOException>());

            using ET.PlayerDataStore store = new ET.PlayerDataStore(
                new[] { PlayerDataModuleRegistration.Create(new PlayerModuleDocumentCodec()) },
                saveDir);

            PlayerDataLoadResult result = store.Load();
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.FailedModuleId, Is.EqualTo((int)GameModuleEnum.Player));
            Assert.That(result.Stage, Is.EqualTo("read"));
        }

        private static List<string> ReadAsmdefReferences(string path)
        {
            return ReadAsmdefStringArray(path, "references");
        }

        private static List<string> ReadAsmdefStringArray(string path, string propertyName)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            List<string> values = new List<string>();
            if (doc.RootElement.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    values.Add(item.GetString());
                }
            }
            return values;
        }
    }
}
