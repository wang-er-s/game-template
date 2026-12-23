using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using YooAsset.Editor;
using UnityObject = UnityEngine.Object;
using UnityScene = UnityEngine.SceneManagement.Scene;

namespace ET.Tests.EditMode
{
    [Category("Asset")]
    public sealed class AssetIntegrityEditModeTests
    {
        private const string ErrorShaderName = "Hidden/InternalErrorShader";
        private const string YiuiCdeTableTypeName = "YIUIFramework.UIBindCDETable";
        private const string YiuiComponentTableTypeName = "YIUIFramework.UIBindComponentTable";
        private const string DynamicTestFontAssetPath = "Assets/Res/Fonts/SourceHanSans/SourceHanSansSC-VF SDF.asset";
        private const string YooAssetCollectorSettingPath = "Assets/Settings/AssetBundleCollectorSetting.asset";
        private const string DefaultYooAssetPackageName = "DefaultPackage";
        private const string RequiredBuiltinDynamicAddress = "Empty";

        private static readonly HashSet<string> TmpRichTextTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "align", "allcaps", "alpha", "b", "br", "color", "cspace", "font", "font-weight",
            "gradient", "i", "indent", "line-height", "line-indent", "link", "lowercase",
            "margin", "mark", "mspace", "nobr", "noparse", "page", "pos", "rotate", "s",
            "size", "smallcaps", "space", "sprite", "strikethrough", "style", "sub", "sup",
            "u", "uppercase", "voffset", "width"
        };

        [Test]
        public void PrefabsUnderRes_HaveNoMissingScripts()
        {
            var violations = new List<string>();
            ForEachPrefabUnderRes(violations, (assetPath, prefab) => CollectMissingScripts(assetPath, prefab, violations));

            Assert.That(
                violations,
                Is.Empty,
                "Missing scripts found in prefabs under Assets/Res:\n"
                    + string.Join("\n", violations)
                    + "\nWhy: 删除/重命名脚本或丢失 .meta GUID 会导致运行时空组件、序列化损坏或 YIUI 报错。"
                    + "\nFix: 在 Unity 中打开对应 Prefab 并定位到报错的层级路径，移除 Missing Script 组件或恢复原 .cs/.meta GUID 后保存。");
        }

        [Test]
        public void PrefabsUnderRes_HaveNoBrokenMaterialsOrErrorShaders()
        {
            var violations = new List<string>();
            ForEachPrefabUnderRes(violations, (assetPath, prefab) => CollectBrokenMaterials(assetPath, prefab, violations));

            Assert.That(
                violations,
                Is.Empty,
                "Broken materials or error shaders found in prefabs under Assets/Res:\n"
                    + string.Join("\n", violations)
                    + "\nWhy: 空材质槽位、丢失材质引用或 Hidden/InternalErrorShader 会导致真机粉红块/隐身或渲染异常。"
                    + "\nFix: 在 Unity 中打开对应 Prefab 定位到报错的 Renderer 或 Graphic，重新指定有效材质/Shader（UI 若需默认材质请清空 m_Material 槽位），排查 Shader 编译报错后保存。");
        }

        [Test]
        public void UiPrefabsUnderRes_HaveValidYiuiBindings()
        {
            var violations = new List<string>();
            int inspectedBindTables = 0;

            ForEachPrefabUnderRes(violations, (assetPath, prefab) =>
            {
                inspectedBindTables += CollectInvalidYiuiBindings(assetPath, prefab, violations);
            });

            Assert.That(
                inspectedBindTables,
                Is.GreaterThan(0),
                "No YIUI binding tables (UIBindCDETable/UIBindComponentTable) were found under Assets/Res."
                    + "\nWhy: 未扫描到任何 YIUI 绑定表说明 UI Prefab 缺失、被移出 Assets/Res 或绑定组件损坏，绑定校验已失效。"
                    + "\nFix: 确认 Assets/Res 下的 UI Prefab 存在且挂载了 UIBindCDETable/UIBindComponentTable，必要时在 Unity 中通过 YIUI 工具重新生成并保存（禁止手改 YIUIGen/）。");
            Assert.That(
                violations,
                Is.Empty,
                "Invalid YIUI bindings found in prefabs under Assets/Res:\n"
                    + string.Join("\n", violations)
                    + "\nWhy: UIBindCDETable.ComponentTable 为空、绑定 Key 为空或 Odin ReferencedUnityObjects 悬空会在打开面板时抛 NullReferenceException。"
                    + "\nFix: 在 Unity 中打开对应 UI Prefab，修复 UIBindCDETable/UIBindComponentTable 中丢失的节点引用并重新通过 YIUI 工具生成代码，禁止手改 YIUIGen/。");
        }

        [Test]
        public void ScenesUnderAssetsScenes_HaveNoMissingScripts()
        {
            var violations = new List<string>();
            ForEachSceneUnderAssetsScenes((scenePath, scene) =>
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    CollectMissingScripts(scenePath, root, violations);
                }
            });

            Assert.That(
                violations,
                Is.Empty,
                "Missing scripts found in scenes under Assets/Scenes:\n"
                    + string.Join("\n", violations)
                    + "\nWhy: 删除/重命名脚本或丢失 .meta GUID 会导致运行时空组件、序列化损坏或 YIUI 报错。"
                    + "\nFix: 在 Unity 中打开对应 Scene 并定位到报错的层级路径，移除 Missing Script 组件或恢复原 .cs/.meta GUID 后保存。");
        }

        [Test]
        [Category("Asset")]
        public void YooAssetCollectors_AreValidAndHaveNoDuplicateAddresses()
        {
            var setting = AssetDatabase.LoadAssetAtPath<BundleCollectorSetting>(YooAssetCollectorSettingPath);
            Assert.That(
                setting,
                Is.Not.Null,
                $"{YooAssetCollectorSettingPath} could not be loaded as BundleCollectorSetting."
                    + "\nWhy: 缺少或损坏的 YooAsset 收集器配置会导致所有按地址加载的资源在打包/仿真模式下失效。"
                    + "\nFix: 确认 Unity/Assets/Settings/AssetBundleCollectorSetting.asset 存在且脚本引用有效。");

            bool wasDirtyBefore = EditorUtility.IsDirty(setting);
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            var configViolations = new List<string>();
            var duplicateAddressViolations = new List<string>();
            BundleCollectorPackage defaultPackage = null;
            int defaultPackageEnabledCollectors = 0;

            foreach (BundleCollectorPackage package in setting.Packages ?? new List<BundleCollectorPackage>())
            {
                if (package == null)
                {
                    configViolations.Add($"{YooAssetCollectorSettingPath}: null package entry.");
                    continue;
                }

                if (string.Equals(package.PackageName, DefaultYooAssetPackageName, StringComparison.Ordinal))
                {
                    defaultPackage = package;
                }

                if (string.IsNullOrEmpty(package.IgnoreRuleName)
                    || !BundleCollectorSettingData.HasAssetIgnoreRuleName(package.IgnoreRuleName))
                {
                    configViolations.Add(
                        $"{YooAssetCollectorSettingPath} [{package.PackageName}]: invalid IgnoreRuleName '{package.IgnoreRuleName}'.");
                }

                foreach (BundleCollectorGroup group in package.Groups ?? new List<BundleCollectorGroup>())
                {
                    if (group == null)
                    {
                        configViolations.Add($"{YooAssetCollectorSettingPath} [{package.PackageName}]: null group entry.");
                        continue;
                    }

                    if (string.IsNullOrEmpty(group.ActiveRuleName)
                        || !BundleCollectorSettingData.HasGroupActiveRuleName(group.ActiveRuleName))
                    {
                        configViolations.Add(
                            $"{YooAssetCollectorSettingPath} [{package.PackageName}/{group.GroupName}]: invalid ActiveRuleName '{group.ActiveRuleName}'.");
                        continue;
                    }

                    IGroupActiveRule activeRule = BundleCollectorSettingData.GetGroupActiveRuleInstance(group.ActiveRuleName);
                    if (!activeRule.IsActiveGroup(new GroupActiveRuleData(group.GroupName)))
                    {
                        continue;
                    }

                    foreach (BundleCollector collector in group.Collectors ?? new List<BundleCollector>())
                    {
                        if (collector == null)
                        {
                            configViolations.Add(
                                $"{YooAssetCollectorSettingPath} [{package.PackageName}/{group.GroupName}]: null collector entry.");
                            continue;
                        }

                        if (collector.CollectorType == ECollectorType.None)
                        {
                            continue;
                        }

                        if (ReferenceEquals(package, defaultPackage))
                        {
                            defaultPackageEnabledCollectors++;
                        }

                        string label = $"{YooAssetCollectorSettingPath} [{package.PackageName}/{group.GroupName}] ({collector.CollectPath})";
                        string fullDiskPath = string.IsNullOrEmpty(collector.CollectPath)
                            ? string.Empty
                            : Path.Combine(projectRoot, collector.CollectPath);
                        bool pathExists = !string.IsNullOrEmpty(collector.CollectPath)
                            && (AssetDatabase.IsValidFolder(collector.CollectPath) || File.Exists(fullDiskPath));
                        if (!pathExists)
                        {
                            configViolations.Add($"{label}: CollectPath does not exist in AssetDatabase/disk.");
                        }

                        string actualGuid = string.IsNullOrEmpty(collector.CollectPath)
                            ? string.Empty
                            : AssetDatabase.AssetPathToGUID(collector.CollectPath);
                        if (string.IsNullOrEmpty(actualGuid)
                            || !string.Equals(collector.CollectorGUID, actualGuid, StringComparison.Ordinal))
                        {
                            configViolations.Add(
                                $"{label}: CollectorGUID mismatch (configured='{collector.CollectorGUID}', actual='{actualGuid}').");
                        }

                        if (string.IsNullOrEmpty(collector.AddressRuleName)
                            || !BundleCollectorSettingData.HasAddressRuleName(collector.AddressRuleName))
                        {
                            configViolations.Add($"{label}: unregistered AddressRuleName '{collector.AddressRuleName}'.");
                        }

                        if (string.IsNullOrEmpty(collector.PackRuleName)
                            || !BundleCollectorSettingData.HasBundlePackRuleName(collector.PackRuleName))
                        {
                            configViolations.Add($"{label}: unregistered PackRuleName '{collector.PackRuleName}'.");
                        }

                        if (string.IsNullOrEmpty(collector.FilterRuleName)
                            || !BundleCollectorSettingData.HasAssetFilterRuleName(collector.FilterRuleName))
                        {
                            configViolations.Add($"{label}: unregistered FilterRuleName '{collector.FilterRuleName}'.");
                        }
                    }
                }
            }

            Assert.That(
                defaultPackage,
                Is.Not.Null,
                $"{YooAssetCollectorSettingPath}: required package '{DefaultYooAssetPackageName}' is missing."
                    + "\nWhy: 运行时初始化与资源加载默认依赖 DefaultPackage。"
                    + "\nFix: 在 AssetBundleCollectorSetting.asset 中恢复 DefaultPackage 配置。");
            Assert.That(
                defaultPackageEnabledCollectors,
                Is.GreaterThan(0),
                $"{YooAssetCollectorSettingPath}: package '{DefaultYooAssetPackageName}' has no enabled collectors."
                    + "\nWhy: 没有启用的收集器意味着任何资源都不会被打包进 DefaultPackage。"
                    + "\nFix: 检查 DefaultPackage 下的分组 ActiveRuleName 与收集器 CollectorType 配置。");
            Assert.That(
                configViolations,
                Is.Empty,
                "Invalid YooAsset collector settings found:\n"
                    + string.Join("\n", configViolations)
                    + "\nWhy: 无效的 CollectPath、过期 CollectorGUID 或未注册规则会导致 YooAsset 构建失败或资源静默漏打。"
                    + "\nFix: 在 Unity YooAsset AssetBundle Collector 窗口修复失效路径/GUID 与规则名并保存 AssetBundleCollectorSetting.asset。");

            bool foundBuiltinEmpty = false;
            foreach (BundleCollectorPackage package in setting.Packages)
            {
                CollectResult collectResult;
                try
                {
                    collectResult = setting.BeginCollect(
                        package.PackageName,
                        simulateBuild: true,
                        useAssetDependencyDB: false,
                        enableAssetPathValidation: true);
                }
                catch (Exception ex)
                {
                    Assert.Fail(
                        $"{YooAssetCollectorSettingPath} [{package.PackageName}]: YooAsset BeginCollect failed: {ex.Message}"
                            + "\nWhy: 收集阶段失败通常由重复可寻址地址、重复收集同一资产或非法路径字符引起，会阻断打包与仿真加载。"
                            + "\nFix: 根据报错中的地址与资产路径重命名冲突文件（按业务加前缀）或修正收集器范围，确保全包地址全局唯一。");
                    return;
                }

                if (package.EnableAddressable)
                {
                    var assetsByAddress = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (CollectAssetInfo collectAsset in collectResult.CollectAssets)
                    {
                        if (collectAsset.CollectorType != ECollectorType.MainAssetCollector
                            || string.IsNullOrEmpty(collectAsset.Address))
                        {
                            continue;
                        }

                        if (!assetsByAddress.TryGetValue(collectAsset.Address, out List<string> paths))
                        {
                            paths = new List<string>();
                            assetsByAddress[collectAsset.Address] = paths;
                        }

                        paths.Add(collectAsset.AssetInfo.AssetPath);

                        if (ReferenceEquals(package, defaultPackage)
                            && string.Equals(collectAsset.Address, RequiredBuiltinDynamicAddress, StringComparison.Ordinal))
                        {
                            foundBuiltinEmpty = true;
                        }
                    }

                    foreach (KeyValuePair<string, List<string>> pair in assetsByAddress)
                    {
                        if (pair.Value.Count > 1)
                        {
                            duplicateAddressViolations.Add(
                                $"[{package.PackageName}] address '{pair.Key}' collides across: {string.Join(", ", pair.Value.OrderBy(p => p, StringComparer.Ordinal))}");
                        }
                    }
                }
            }

            if (!wasDirtyBefore)
            {
                Assert.That(
                    EditorUtility.IsDirty(setting),
                    Is.False,
                    $"{YooAssetCollectorSettingPath} became dirty during read-only collector validation."
                        + "\nWhy: 资产门禁扫描不得修改或脏化源 AssetBundleCollectorSetting.asset。"
                        + "\nFix: 保持收集校验使用只读 BeginCollect(simulateBuild: true, useAssetDependencyDB: false)，禁止调用 FixConfigError/SaveFile。");
            }

            Assert.That(
                duplicateAddressViolations,
                Is.Empty,
                "Duplicate YooAsset addressable locations found (case-insensitive check):\n"
                    + string.Join("\n", duplicateAddressViolations)
                    + "\nWhy: AddressByFileName 下同名或仅大小写不同的可寻址资产会导致真机/跨平台加载命中错误资产或构包失败。"
                    + "\nFix: 为冲突资产添加业务前缀以保证全包可寻址文件名全局唯一（如 shop_icon、sfx_click），或将仅被 Prefab 引用的素材移出 LoadAssets/。");

            Assert.That(
                foundBuiltinEmpty,
                Is.True,
                $"{YooAssetCollectorSettingPath} [{DefaultYooAssetPackageName}]: built-in dynamic asset '{RequiredBuiltinDynamicAddress}' was not collected."
                    + "\nWhy: 模板内置动态资源 Empty 未被采集说明 LoadAssets 收集器未生效或源图丢失。"
                    + "\nFix: 确认 Assets/Res/LoadAssets/UI/Common/Empty.png 存在且 LoadAssets 分组指向 Assets/Res/LoadAssets（CollectAll + AddressByFileName）。");
        }

        [Test]
        public void PrefabsAndScenes_TmpStaticTexts_HaveAvailableGlyphs()
        {
            var violations = new List<string>();
            List<TMP_FontAsset> projectFonts = LoadAllProjectFontAssets();
            Dictionary<string, TMP_FontAsset> fontsByName = BuildFontNameIndex(projectFonts);

            using (var glyphCache = new TmpGlyphLookupCache())
            {
                ForEachPrefabUnderRes(violations, (assetPath, prefab) =>
                {
                    CollectMissingTmpGlyphs(assetPath, prefab, glyphCache, fontsByName, violations);
                });

                ForEachSceneUnderAssetsScenes((scenePath, scene) =>
                {
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        CollectMissingTmpGlyphs(scenePath, root, glyphCache, fontsByName, violations);
                    }
                });
            }

            foreach (TMP_FontAsset fontAsset in projectFonts)
            {
                Assert.That(
                    EditorUtility.IsDirty(fontAsset),
                    Is.False,
                    $"TMP_FontAsset '{AssetDatabase.GetAssetPath(fontAsset)}' became dirty during read-only glyph validation."
                        + "\nWhy: 资产门禁扫描不得修改或脏化源 TMP_FontAsset/图集。"
                        + "\nFix: 确保字形检查仅使用只读查询（characterLookupTable 与 FontEngine.TryGetGlyphIndex），禁止触发 tryAddCharacter。");
            }

            Assert.That(
                violations,
                Is.Empty,
                "Missing TMP glyphs found in static texts under Assets/Res or Assets/Scenes:\n"
                    + string.Join("\n", violations)
                    + "\nWhy: Prefab/Scene 中 TMP_Text 的固定文本若包含当前字体及其 Fallback 链缺失的字符，运行时会显示为方框（□）或空白。"
                    + "\nFix: 为对应 TMP_FontAsset 补齐缺失字形（静态字体重新生成图集，或为字体/TMP_Settings 添加包含该字符的 Fallback 字体），或修改固定文本为受支持字符。");
        }

        [Test]
        public void TmpGlyphValidator_AcceptsPresentGlyphs_Fallbacks_AndRichTextTags()
        {
            TMP_FontAsset primaryFont = CreateInMemoryStaticFont("TestStaticPrimaryFont", 'O', 'K', 'A', '<', '>', '/', 'b');
            TMP_FontAsset fallbackFont = CreateInMemoryStaticFont("TestStaticFallbackFont", 0x2714u, 0xE001u);
            TMP_FontAsset switchFont = CreateInMemoryStaticFont("TestStaticSwitchFont", 0x2605u);
            try
            {
                primaryFont.fallbackFontAssetTable = new List<TMP_FontAsset> { fallbackFont };
                // Include a cycle to verify fallback traversal terminates safely.
                fallbackFont.fallbackFontAssetTable = new List<TMP_FontAsset> { primaryFont };

                var fontsByName = new Dictionary<string, TMP_FontAsset>(StringComparer.OrdinalIgnoreCase)
                {
                    [primaryFont.name] = primaryFont,
                    [fallbackFont.name] = fallbackFont,
                    [switchFont.name] = switchFont
                };

                var violations = new List<string>();
                using (var glyphCache = new TmpGlyphLookupCache())
                {
                    CollectMissingTmpGlyphs(
                        "Memory/PositiveRichText.prefab",
                        "Root/Label",
                        "<sprite name=\"foo\"><b><color=#FFF>OK</color></b><#00FF00>A</color>\r\n\t \u00A0\u200B\uFEFF\u2714\uE001<font=\"TestStaticSwitchFont\">\u2605</font><noparse><b>OK</b></noparse>",
                        primaryFont,
                        richText: true,
                        glyphCache,
                        fontsByName,
                        violations);

                    CollectMissingTmpGlyphs(
                        "Memory/PositivePlainText.prefab",
                        "Root/Plain",
                        "<b>OK</b>",
                        primaryFont,
                        richText: false,
                        glyphCache,
                        fontsByName,
                        violations);
                }

                Assert.That(violations, Is.Empty, "Expected all valid primary/fallback/rich-text/plain-text cases to pass:\n" + string.Join("\n", violations));
            }
            finally
            {
                UnityObject.DestroyImmediate(switchFont);
                UnityObject.DestroyImmediate(fallbackFont);
                UnityObject.DestroyImmediate(primaryFont);
            }
        }

        [Test]
        public void TmpGlyphValidator_DynamicFont_ChecksSourceReadOnlyWithoutDirtyingAsset()
        {
            TMP_FontAsset dynamicFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynamicTestFontAssetPath);
            if (dynamicFont == null || dynamicFont.atlasPopulationMode != AtlasPopulationMode.Dynamic || dynamicFont.sourceFontFile == null)
            {
                Assert.Ignore($"Dynamic TMP_FontAsset not found at '{DynamicTestFontAssetPath}'.");
            }

            int cachedCountBefore = dynamicFont.characterLookupTable != null ? dynamicFont.characterLookupTable.Count : 0;
            Assert.That(EditorUtility.IsDirty(dynamicFont), Is.False);

            var emptyIndex = new Dictionary<string, TMP_FontAsset>(StringComparer.OrdinalIgnoreCase);
            using (var glyphCache = new TmpGlyphLookupCache())
            {
                var presentViolations = new List<string>();
                CollectMissingTmpGlyphs(
                    "Memory/DynamicPresent.prefab",
                    "Canvas/Text",
                    "测验",
                    dynamicFont,
                    richText: true,
                    glyphCache,
                    emptyIndex,
                    presentViolations);

                Assert.That(presentViolations, Is.Empty, "Dynamic font should validate uncached glyphs against sourceFontFile without false positives.");

                var missingViolations = new List<string>();
                CollectMissingTmpGlyphs(
                    "Memory/DynamicMissing.prefab",
                    "Canvas/Text",
                    "\u2714\uE000",
                    dynamicFont,
                    richText: true,
                    glyphCache,
                    emptyIndex,
                    missingViolations);

                Assert.That(missingViolations, Has.Some.Contains("U+2714").And.Some.Contains(dynamicFont.name));
                Assert.That(missingViolations, Has.Some.Contains("U+E000").And.Some.Contains(dynamicFont.name));
            }

            int cachedCountAfter = dynamicFont.characterLookupTable != null ? dynamicFont.characterLookupTable.Count : 0;
            Assert.That(cachedCountAfter, Is.EqualTo(cachedCountBefore), "Read-only dynamic glyph check must not mutate characterLookupTable.");
            Assert.That(EditorUtility.IsDirty(dynamicFont), Is.False, "Read-only dynamic glyph check must not dirty TMP_FontAsset.");
            Assert.That(EditorUtility.IsDirty(dynamicFont.sourceFontFile), Is.False, "Read-only dynamic glyph check must not dirty sourceFontFile.");
        }

        private static void ForEachSceneUnderAssetsScenes(Action<string, UnityScene> inspectScene)
        {
            string[] guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" });
            foreach (string guid in guids)
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(guid);
                if (!scenePath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                UnityScene scene = SceneManager.GetSceneByPath(scenePath);
                bool openedByTest = false;
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    openedByTest = true;
                }

                try
                {
                    inspectScene(scenePath, scene);
                }
                finally
                {
                    if (openedByTest && scene.IsValid() && scene.isLoaded)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
        }

        private static void ForEachPrefabUnderRes(List<string> violations, Action<string, GameObject> inspectPrefab)
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Res" });
            foreach (string guid in guids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                {
                    violations.Add($"{assetPath}: failed to load prefab");
                    continue;
                }

                inspectPrefab(assetPath, prefab);
            }
        }

        private static void CollectMissingScripts(string assetPath, GameObject root, List<string> violations)
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform transform in transforms)
            {
                int missingCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject);
                if (missingCount > 0)
                {
                    violations.Add($"{assetPath} -> {GetHierarchyPath(transform)} ({missingCount} missing script(s))");
                }
            }
        }

        private static void CollectBrokenMaterials(string assetPath, GameObject root, List<string> violations)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                if (materials == null)
                {
                    continue;
                }

                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null)
                    {
                        violations.Add($"{assetPath} -> {GetHierarchyPath(renderer.transform)} ({renderer.GetType().Name}.sharedMaterials[{i}] is null)");
                        continue;
                    }

                    ValidateMaterialShader(assetPath, renderer.transform, $"{renderer.GetType().Name}.sharedMaterials[{i}]", material, violations);
                }
            }

            Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
            foreach (Graphic graphic in graphics)
            {
                using (var serializedGraphic = new SerializedObject(graphic))
                {
                    SerializedProperty materialProperty = serializedGraphic.FindProperty("m_Material");
                    if (materialProperty == null)
                    {
                        continue;
                    }

                    Material explicitMaterial = materialProperty.objectReferenceValue as Material;
                    if (explicitMaterial == null)
                    {
                        if (materialProperty.objectReferenceInstanceIDValue != 0)
                        {
                            violations.Add($"{assetPath} -> {GetHierarchyPath(graphic.transform)} ({graphic.GetType().Name}.m_Material is missing)");
                        }

                        continue;
                    }

                    if (explicitMaterial == graphic.defaultMaterial)
                    {
                        continue;
                    }

                    ValidateMaterialShader(assetPath, graphic.transform, $"{graphic.GetType().Name}.material", explicitMaterial, violations);
                }
            }
        }

        private static void ValidateMaterialShader(
            string assetPath,
            Transform target,
            string sourceLabel,
            Material material,
            List<string> violations)
        {
            if (material.shader == null)
            {
                violations.Add($"{assetPath} -> {GetHierarchyPath(target)} ({sourceLabel} '{material.name}' has null shader)");
                return;
            }

            if (string.Equals(material.shader.name, ErrorShaderName, StringComparison.Ordinal))
            {
                violations.Add($"{assetPath} -> {GetHierarchyPath(target)} ({sourceLabel} '{material.name}' uses {ErrorShaderName})");
            }
        }

        private static int CollectInvalidYiuiBindings(string assetPath, GameObject root, List<string> violations)
        {
            int inspectedCount = 0;
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour == null)
                {
                    continue;
                }

                Type behaviourType = behaviour.GetType();
                string fullName = behaviourType.FullName;
                if (string.Equals(fullName, YiuiCdeTableTypeName, StringComparison.Ordinal))
                {
                    inspectedCount++;
                    ValidateCdeTable(assetPath, behaviour, violations);
                }
                else if (string.Equals(fullName, YiuiComponentTableTypeName, StringComparison.Ordinal))
                {
                    inspectedCount++;
                    ValidateComponentTable(assetPath, behaviour, behaviourType, violations);
                }
            }

            return inspectedCount;
        }

        private static void ValidateCdeTable(string assetPath, MonoBehaviour cdeTable, List<string> violations)
        {
            using (var serializedCde = new SerializedObject(cdeTable))
            {
                SerializedProperty componentTableProperty = serializedCde.FindProperty("ComponentTable");
                if (componentTableProperty == null || componentTableProperty.objectReferenceValue == null)
                {
                    violations.Add($"{assetPath} -> {GetHierarchyPath(cdeTable.transform)} (UIBindCDETable.ComponentTable is null/missing)");
                }

                CollectBrokenOdinObjectReferences(assetPath, cdeTable.transform, "UIBindCDETable", serializedCde, violations);
            }
        }

        private static void ValidateComponentTable(
            string assetPath,
            MonoBehaviour componentTable,
            Type componentTableType,
            List<string> violations)
        {
            PropertyInfo allBindDicProperty = componentTableType.GetProperty("AllBindDic", BindingFlags.Instance | BindingFlags.Public);
            if (allBindDicProperty == null)
            {
                violations.Add($"{assetPath} -> {GetHierarchyPath(componentTable.transform)} (UIBindComponentTable.AllBindDic property not found)");
            }
            else if (allBindDicProperty.GetValue(componentTable) is IReadOnlyDictionary<string, UnityObject> allBindDic)
            {
                foreach (KeyValuePair<string, UnityObject> pair in allBindDic)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key))
                    {
                        violations.Add($"{assetPath} -> {GetHierarchyPath(componentTable.transform)} (UIBindComponentTable has empty binding key)");
                    }

                    if (pair.Value == null)
                    {
                        violations.Add($"{assetPath} -> {GetHierarchyPath(componentTable.transform)} (UIBindComponentTable binding '{pair.Key}' is null/missing)");
                    }
                }
            }
            else
            {
                violations.Add($"{assetPath} -> {GetHierarchyPath(componentTable.transform)} (UIBindComponentTable.AllBindDic is null or unexpected type)");
            }

            using (var serializedTable = new SerializedObject(componentTable))
            {
                CollectBrokenOdinObjectReferences(assetPath, componentTable.transform, "UIBindComponentTable", serializedTable, violations);
            }
        }

        private static void CollectBrokenOdinObjectReferences(
            string assetPath,
            Transform target,
            string componentLabel,
            SerializedObject serializedObject,
            List<string> violations)
        {
            SerializedProperty refsProperty = serializedObject.FindProperty("serializationData.ReferencedUnityObjects");
            if (refsProperty == null || !refsProperty.isArray)
            {
                return;
            }

            for (int i = 0; i < refsProperty.arraySize; i++)
            {
                SerializedProperty element = refsProperty.GetArrayElementAtIndex(i);
                if (element.objectReferenceValue == null)
                {
                    violations.Add($"{assetPath} -> {GetHierarchyPath(target)} ({componentLabel}.serializationData.ReferencedUnityObjects[{i}] is null/missing)");
                }
            }
        }

        private static List<TMP_FontAsset> LoadAllProjectFontAssets()
        {
            var fonts = new List<TMP_FontAsset>();
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font != null)
                {
                    fonts.Add(font);
                }
            }

            return fonts;
        }

        private static Dictionary<string, TMP_FontAsset> BuildFontNameIndex(List<TMP_FontAsset> fonts)
        {
            var index = new Dictionary<string, TMP_FontAsset>(StringComparer.OrdinalIgnoreCase);
            foreach (TMP_FontAsset font in fonts)
            {
                if (font != null && !string.IsNullOrEmpty(font.name) && !index.ContainsKey(font.name))
                {
                    index[font.name] = font;
                }
            }

            return index;
        }

        private static TMP_FontAsset CreateInMemoryStaticFont(string fontName, params uint[] codePoints)
        {
            TMP_FontAsset font = ScriptableObject.CreateInstance<TMP_FontAsset>();
            font.name = fontName;
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            // Non-zero m_AtlasPadding prevents ReadFontAssetDefinition from dereferencing null material.
            using (var serializedFont = new SerializedObject(font))
            {
                SerializedProperty paddingProp = serializedFont.FindProperty("m_AtlasPadding");
                if (paddingProp != null)
                {
                    paddingProp.intValue = 5;
                    serializedFont.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var glyph = new Glyph(1, new GlyphMetrics(10f, 10f, 0f, 10f, 10f), new GlyphRect(0, 0, 10, 10));
            font.glyphTable.Add(glyph);
            foreach (uint codePoint in codePoints)
            {
                font.characterTable.Add(new TMP_Character(codePoint, font, glyph));
            }

            font.ReadFontAssetDefinition();
            return font;
        }

        private static void CollectMissingTmpGlyphs(
            string assetPath,
            GameObject root,
            TmpGlyphLookupCache glyphCache,
            Dictionary<string, TMP_FontAsset> fontsByName,
            List<string> violations)
        {
            TMP_Text[] tmpTexts = root.GetComponentsInChildren<TMP_Text>(true);
            foreach (TMP_Text tmpText in tmpTexts)
            {
                if (tmpText == null || string.IsNullOrEmpty(tmpText.text))
                {
                    continue;
                }

                CollectMissingTmpGlyphs(
                    assetPath,
                    GetHierarchyPath(tmpText.transform),
                    tmpText.text,
                    tmpText.font,
                    tmpText.richText,
                    glyphCache,
                    fontsByName,
                    violations);
            }
        }

        private static void CollectMissingTmpGlyphs(
            string assetPath,
            string hierarchyPath,
            string text,
            TMP_FontAsset assignedFont,
            bool richText,
            TmpGlyphLookupCache glyphCache,
            Dictionary<string, TMP_FontAsset> fontsByName,
            List<string> violations)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            TMP_FontAsset baseFont = assignedFont != null ? assignedFont : TMP_Settings.defaultFontAsset;
            var fontStack = new Stack<TMP_FontAsset>();
            fontStack.Push(baseFont);

            var reportedMissing = new HashSet<(TMP_FontAsset, uint)>();
            bool reportedNullFont = false;
            bool inNoParse = false;

            int i = 0;
            while (i < text.Length)
            {
                if (richText && text[i] == '<')
                {
                    if (inNoParse)
                    {
                        if (TryParseClosingNoParseTag(text, i, out int afterNoParse))
                        {
                            inNoParse = false;
                            i = afterNoParse;
                            continue;
                        }
                    }
                    else if (TryParseTmpRichTag(text, i, out int afterTag, out string tagName, out bool isClosing, out string tagValue))
                    {
                        if (!isClosing && string.Equals(tagName, "noparse", StringComparison.OrdinalIgnoreCase))
                        {
                            inNoParse = true;
                        }
                        else if (!isClosing && string.Equals(tagName, "font", StringComparison.OrdinalIgnoreCase))
                        {
                            TMP_FontAsset switched = ResolveRichTextFont(tagValue, baseFont, fontsByName);
                            fontStack.Push(switched != null ? switched : fontStack.Peek());
                        }
                        else if (isClosing && string.Equals(tagName, "font", StringComparison.OrdinalIgnoreCase))
                        {
                            if (fontStack.Count > 1)
                            {
                                fontStack.Pop();
                            }
                        }

                        i = afterTag;
                        continue;
                    }
                }

                uint codePoint = ReadUnicodeCodePoint(text, ref i);
                if (ShouldSkipCodePoint(codePoint))
                {
                    continue;
                }

                TMP_FontAsset activeFont = fontStack.Peek();
                if (activeFont == null)
                {
                    if (!reportedNullFont)
                    {
                        reportedNullFont = true;
                        violations.Add(
                            $"{assetPath} -> {hierarchyPath} (TMP_Text has null font and TMP_Settings.defaultFontAsset is null; first char '{FormatCodePoint(codePoint)}' U+{codePoint:X4})");
                    }

                    continue;
                }

                if (!glyphCache.HasGlyphWithFallbacks(activeFont, codePoint) && reportedMissing.Add((activeFont, codePoint)))
                {
                    violations.Add(
                        $"{assetPath} -> {hierarchyPath} (TMP_Text missing glyph '{FormatCodePoint(codePoint)}' U+{codePoint:X4} in font '{activeFont.name}')");
                }
            }
        }

        private static uint ReadUnicodeCodePoint(string text, ref int index)
        {
            char c = text[index];
            if (char.IsHighSurrogate(c) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                uint codePoint = (uint)char.ConvertToUtf32(c, text[index + 1]);
                index += 2;
                return codePoint;
            }

            index++;
            return c;
        }

        private static bool ShouldSkipCodePoint(uint codePoint)
        {
            if (codePoint <= 0x001Fu
                || (codePoint >= 0x007Fu && codePoint <= 0x009Fu)
                || codePoint == 0x0020u
                || codePoint == 0x00A0u
                || codePoint == 0x00ADu
                || (codePoint >= 0xFE00u && codePoint <= 0xFE0Fu)
                || (codePoint >= 0xE0100u && codePoint <= 0xE01EFu))
            {
                return true;
            }

            if (codePoint <= 0xFFFFu)
            {
                UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory((char)codePoint);
                return category == UnicodeCategory.Control
                    || category == UnicodeCategory.Format
                    || category == UnicodeCategory.SpaceSeparator
                    || category == UnicodeCategory.LineSeparator
                    || category == UnicodeCategory.ParagraphSeparator;
            }

            return false;
        }

        private static bool TryParseClosingNoParseTag(string text, int startIndex, out int nextIndex)
        {
            nextIndex = startIndex;
            if (!TryFindTagEnd(text, startIndex, out int closeIndex))
            {
                return false;
            }

            string inner = text.Substring(startIndex + 1, closeIndex - startIndex - 1).Trim();
            if (!string.Equals(inner, "/noparse", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            nextIndex = closeIndex + 1;
            return true;
        }

        private static bool TryParseTmpRichTag(
            string text,
            int startIndex,
            out int nextIndex,
            out string tagName,
            out bool isClosing,
            out string tagValue)
        {
            nextIndex = startIndex;
            tagName = null;
            isClosing = false;
            tagValue = null;

            if (!TryFindTagEnd(text, startIndex, out int closeIndex))
            {
                return false;
            }

            int pos = startIndex + 1;
            if (pos >= closeIndex)
            {
                return false;
            }

            if (text[pos] == '/')
            {
                isClosing = true;
                pos++;
            }

            if (!isClosing && pos < closeIndex && text[pos] == '#')
            {
                int hexLen = closeIndex - (pos + 1);
                if (hexLen != 3 && hexLen != 4 && hexLen != 6 && hexLen != 8)
                {
                    return false;
                }

                for (int k = pos + 1; k < closeIndex; k++)
                {
                    if (!IsHexDigit(text[k]))
                    {
                        return false;
                    }
                }

                tagName = "#";
                nextIndex = closeIndex + 1;
                return true;
            }

            int nameStart = pos;
            while (pos < closeIndex && (IsAsciiLetter(text[pos]) || text[pos] == '-'))
            {
                pos++;
            }

            if (pos == nameStart)
            {
                return false;
            }

            if (pos < closeIndex && text[pos] != '=' && text[pos] != ' ' && text[pos] != '\t')
            {
                return false;
            }

            string candidateName = text.Substring(nameStart, pos - nameStart);
            if (!TmpRichTextTags.Contains(candidateName))
            {
                return false;
            }

            tagName = candidateName;
            if (!isClosing && pos < closeIndex && text[pos] == '=')
            {
                tagValue = ExtractTagValue(text, pos + 1, closeIndex);
            }

            nextIndex = closeIndex + 1;
            return true;
        }

        private static bool TryFindTagEnd(string text, int startIndex, out int closeIndex)
        {
            closeIndex = -1;
            char quote = '\0';
            for (int i = startIndex + 1; i < text.Length; i++)
            {
                char c = text[i];
                if (quote != '\0')
                {
                    if (c == quote)
                    {
                        quote = '\0';
                    }

                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    quote = c;
                    continue;
                }

                if (c == '<')
                {
                    return false;
                }

                if (c == '>')
                {
                    closeIndex = i;
                    return true;
                }
            }

            return false;
        }

        private static string ExtractTagValue(string text, int startIndex, int closeIndex)
        {
            int pos = startIndex;
            while (pos < closeIndex && (text[pos] == ' ' || text[pos] == '\t'))
            {
                pos++;
            }

            if (pos >= closeIndex)
            {
                return string.Empty;
            }

            char first = text[pos];
            if (first == '"' || first == '\'')
            {
                int endQuote = text.IndexOf(first, pos + 1, closeIndex - (pos + 1));
                if (endQuote >= 0)
                {
                    return text.Substring(pos + 1, endQuote - pos - 1);
                }

                return text.Substring(pos + 1, closeIndex - pos - 1);
            }

            int end = pos;
            while (end < closeIndex && text[end] != ' ' && text[end] != '\t')
            {
                end++;
            }

            return text.Substring(pos, end - pos);
        }

        private static TMP_FontAsset ResolveRichTextFont(
            string fontName,
            TMP_FontAsset baseFont,
            Dictionary<string, TMP_FontAsset> fontsByName)
        {
            if (string.IsNullOrWhiteSpace(fontName))
            {
                return null;
            }

            if (string.Equals(fontName, "default", StringComparison.OrdinalIgnoreCase))
            {
                return TMP_Settings.defaultFontAsset != null ? TMP_Settings.defaultFontAsset : baseFont;
            }

            if (fontsByName != null && fontsByName.TryGetValue(fontName, out TMP_FontAsset indexed))
            {
                return indexed;
            }

            string resourcePath = string.IsNullOrEmpty(TMP_Settings.defaultFontAssetPath)
                ? fontName
                : TMP_Settings.defaultFontAssetPath + fontName;
            return Resources.Load<TMP_FontAsset>(resourcePath);
        }

        private static bool IsAsciiLetter(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        private static bool IsHexDigit(char c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }

        private static string FormatCodePoint(uint codePoint)
        {
            return codePoint <= 0xFFFFu ? ((char)codePoint).ToString() : char.ConvertFromUtf32((int)codePoint);
        }

        private sealed class TmpGlyphLookupCache : IDisposable
        {
            private readonly Dictionary<(TMP_FontAsset, uint), bool> directGlyphCache = new Dictionary<(TMP_FontAsset, uint), bool>();
            private readonly HashSet<TMP_FontAsset> visited = new HashSet<TMP_FontAsset>();
            private bool fontEngineInitialized;
            private TMP_FontAsset loadedFontAsset;
            private bool loadedFontSucceeded;

            public bool HasGlyphWithFallbacks(TMP_FontAsset rootFont, uint codePoint)
            {
                visited.Clear();
                if (HasGlyphRecursive(rootFont, codePoint))
                {
                    return true;
                }

                List<TMP_FontAsset> globalFallbacks = TMP_Settings.fallbackFontAssets;
                if (globalFallbacks != null)
                {
                    foreach (TMP_FontAsset fallback in globalFallbacks)
                    {
                        if (HasGlyphRecursive(fallback, codePoint))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            public void Dispose()
            {
                UnloadCurrentFace();
            }

            private bool HasGlyphRecursive(TMP_FontAsset fontAsset, uint codePoint)
            {
                if (fontAsset == null || !visited.Add(fontAsset))
                {
                    return false;
                }

                if (HasGlyphDirect(fontAsset, codePoint))
                {
                    return true;
                }

                List<TMP_FontAsset> fallbacks = fontAsset.fallbackFontAssetTable;
                if (fallbacks != null)
                {
                    foreach (TMP_FontAsset fallback in fallbacks)
                    {
                        if (HasGlyphRecursive(fallback, codePoint))
                        {
                            return true;
                        }
                    }
                }

                return false;
            }

            private bool HasGlyphDirect(TMP_FontAsset fontAsset, uint codePoint)
            {
                var key = (fontAsset, codePoint);
                if (directGlyphCache.TryGetValue(key, out bool cached))
                {
                    return cached;
                }

                bool found = false;
                Dictionary<uint, TMP_Character> lookupTable = fontAsset.characterLookupTable;
                if (lookupTable != null && lookupTable.ContainsKey(codePoint))
                {
                    found = true;
                }
                else if (fontAsset.atlasPopulationMode == AtlasPopulationMode.Dynamic
                    || fontAsset.atlasPopulationMode == AtlasPopulationMode.DynamicOS)
                {
                    found = HasGlyphInSourceFontReadOnly(fontAsset, codePoint);
                }

                directGlyphCache[key] = found;
                return found;
            }

            private bool HasGlyphInSourceFontReadOnly(TMP_FontAsset fontAsset, uint codePoint)
            {
                if (loadedFontAsset != fontAsset)
                {
                    UnloadCurrentFace();
                    loadedFontAsset = fontAsset;
                    loadedFontSucceeded = TryLoadFontFaceReadOnly(fontAsset);
                }

                if (!loadedFontSucceeded)
                {
                    return false;
                }

                return FontEngine.TryGetGlyphIndex(codePoint, out uint glyphIndex) && glyphIndex != 0;
            }

            private bool TryLoadFontFaceReadOnly(TMP_FontAsset fontAsset)
            {
                if (!fontEngineInitialized)
                {
                    if (FontEngine.InitializeFontEngine() != FontEngineError.Success)
                    {
                        return false;
                    }

                    fontEngineInitialized = true;
                }

                if (fontAsset.atlasPopulationMode == AtlasPopulationMode.Dynamic)
                {
                    if (fontAsset.sourceFontFile == null)
                    {
                        return false;
                    }

                    return FontEngine.LoadFontFace(fontAsset.sourceFontFile) == FontEngineError.Success;
                }

                if (fontAsset.atlasPopulationMode == AtlasPopulationMode.DynamicOS)
                {
                    string family = fontAsset.faceInfo.familyName;
                    string style = fontAsset.faceInfo.styleName;
                    if (string.IsNullOrEmpty(family))
                    {
                        return false;
                    }

                    return FontEngine.LoadFontFace(family, style ?? string.Empty) == FontEngineError.Success;
                }

                return false;
            }

            private void UnloadCurrentFace()
            {
                if (loadedFontSucceeded)
                {
                    FontEngine.UnloadFontFace();
                    loadedFontSucceeded = false;
                }

                loadedFontAsset = null;
            }
        }

        private static string GetHierarchyPath(Transform target)
        {
            var segments = new Stack<string>();
            Transform current = target;
            while (current != null)
            {
                segments.Push(current.name);
                current = current.parent;
            }

            return string.Join("/", segments);
        }
    }
}
