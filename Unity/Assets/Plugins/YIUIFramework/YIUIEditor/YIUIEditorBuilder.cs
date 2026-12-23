#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using YIUIFramework.Editor;

namespace YIUIFramework
{
    public static class YIUIEditorBuilder
    {
        public static void ConfigurePanel(
            UIBindCDETable cde,
            string pkgName,
            string resName,
            EUICodeType codeType = EUICodeType.Panel,
            EPanelLayer layer = EPanelLayer.Panel,
            bool isSplitData = false)
        {
            if (cde == null)
            {
                throw new ArgumentNullException(nameof(cde));
            }

            if (cde.ComponentTable == null)
            {
                cde.ComponentTable = cde.gameObject.GetOrAddComponent<UIBindComponentTable>();
            }

            cde.PkgName = pkgName;
            cde.ResName = resName;
            cde.UICodeType = codeType;
            cde.PanelLayer = layer;
            cde.IsSplitData = isSplitData;

            EditorUtility.SetDirty(cde.ComponentTable);
            EditorUtility.SetDirty(cde);
        }

        public static int MarkUnboundNodesIgnored(GameObject root, ISet<Transform> keepBound = null)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            return MarkUnboundNodesIgnoredRecursive(root.transform, root.transform, keepBound);
        }

        public static bool RefreshBindings(UIBindCDETable cde)
        {
            if (!ValidateCdeForNonInteractiveOperation(cde, requirePrefabAsset: false))
            {
                return false;
            }

            if (cde.ComponentTable == null)
            {
                cde.ComponentTable = cde.gameObject.GetOrAddComponent<UIBindComponentTable>();
            }

            cde.ComponentTable.RefreshAllComponent();
            bool checkedOk = cde.AutoCheck();
            if (checkedOk)
            {
                EditorUtility.SetDirty(cde.ComponentTable);
                EditorUtility.SetDirty(cde);
            }

            return checkedOk;
        }

        public static bool SplitPanelSource(UIBindCDETable source, bool tips = false)
        {
            if (source == null)
            {
                Debug.LogError("[YIUIEditorBuilder] SplitPanelSource failed: source is null.");
                return false;
            }

            if (UIOperationHelper.IsPlaying())
            {
                Debug.LogError($"[YIUIEditorBuilder] SplitPanelSource failed: editor is playing ({source.name}).");
                return false;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(source))
            {
                Debug.LogError($"[YIUIEditorBuilder] SplitPanelSource failed: cannot operate on prefab instance ({source.name}).");
                return false;
            }

            if (!source.IsSplitData)
            {
                Debug.LogError($"[YIUIEditorBuilder] SplitPanelSource failed: source.IsSplitData is false ({source.name}).");
                return false;
            }

            if (!ValidateCdePrefabPath(source))
            {
                return false;
            }

            if (!source.AutoCheck())
            {
                return false;
            }

            return UIPanelSourceSplit.Do(source, tips);
        }

        public static bool GenerateCode(UIBindCDETable cde, bool refreshAssetDatabase = false, bool tips = false)
        {
            if (!ValidateCdeForNonInteractiveOperation(cde, requirePrefabAsset: true))
            {
                return false;
            }

            if (!RefreshBindings(cde))
            {
                return false;
            }

            cde.CreateUICode(refreshAssetDatabase, tips);
            return true;
        }

        public static GameObject ConvertExtractedPrefabToPanel(
            string extractedPrefabPath,
            string pkgName,
            string panelName = null,
            EPanelLayer layer = EPanelLayer.Panel,
            bool moveDependencies = true,
            bool generateCode = true,
            bool includeBlockBg = true)
        {
            if (UIOperationHelper.IsPlaying())
            {
                Debug.LogError("[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: editor is playing.");
                return null;
            }

            if (string.IsNullOrEmpty(extractedPrefabPath))
            {
                Debug.LogError("[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: extractedPrefabPath is empty.");
                return null;
            }

            string normalizedSourcePath = extractedPrefabPath.Replace("\\", "/");
            GameObject extractedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(normalizedSourcePath);
            if (extractedPrefab == null)
            {
                Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: cannot load prefab at '{normalizedSourcePath}'.");
                return null;
            }

            string cleanPkg = SanitizeIdentifier(pkgName);
            if (string.IsNullOrEmpty(cleanPkg))
            {
                Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: invalid pkgName '{pkgName}'.");
                return null;
            }

            string rawPanelName = string.IsNullOrEmpty(panelName) ? extractedPrefab.name : panelName;
            string cleanPanelName = NormalizePanelName(rawPanelName);
            if (string.IsNullOrEmpty(cleanPanelName))
            {
                Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: invalid panelName '{rawPanelName}'.");
                return null;
            }

            string pkgRoot = $"{UIStaticHelper.UIProjectResPath}/{cleanPkg}";
            string sourceDir = $"{pkgRoot}/{UIStaticHelper.UISource}";
            string prefabsDir = $"{pkgRoot}/{UIStaticHelper.UIPrefabs}";
            string spritesDir = $"{pkgRoot}/{UIStaticHelper.UISprites}";
            string atlasDir = $"{pkgRoot}/{UIStaticHelper.UIAtlas}";
            EnsureAssetFolder(sourceDir);
            EnsureAssetFolder(prefabsDir);
            EnsureAssetFolder(spritesDir);
            EnsureAssetFolder(atlasDir);

            if (moveDependencies && !MoveExtractedDependencies(normalizedSourcePath, cleanPkg, extractedPrefab.name))
            {
                return null;
            }

            string sourceName = $"{cleanPanelName}{UIStaticHelper.UISource}";
            string sourcePrefabPath = $"{sourceDir}/{sourceName}.prefab";
            string panelPrefabPath = $"{prefabsDir}/{cleanPanelName}.prefab";

            GameObject panelRoot = new GameObject(sourceName);
            try
            {
                RectTransform panelRect = panelRoot.GetOrAddComponent<RectTransform>();
                panelRoot.GetOrAddComponent<CanvasRenderer>();
                UIBindComponentTable compTable = panelRoot.GetOrAddComponent<UIBindComponentTable>();
                UIBindCDETable cdeTable = panelRoot.GetOrAddComponent<UIBindCDETable>();
                cdeTable.ComponentTable = compTable;
                cdeTable.PkgName = cleanPkg;
                cdeTable.ResName = sourceName;
                cdeTable.UICodeType = EUICodeType.Panel;
                cdeTable.PanelLayer = layer;
                cdeTable.IsSplitData = true;
                cdeTable.PanelOption |= EPanelOption.TimeCache;
                cdeTable.PanelSplitData.Panel = panelRoot;
                panelRect.ResetToFullScreen();

                if (includeBlockBg)
                {
                    GameObject bgGo = new GameObject("UIBlockBG");
                    RectTransform bgRect = bgGo.GetOrAddComponent<RectTransform>();
                    bgGo.GetOrAddComponent<CanvasRenderer>();
                    bgGo.GetOrAddComponent<UIBlock>();
                    bgRect.SetParent(panelRect, false);
                    bgRect.ResetToFullScreen();
                }

                GameObject contentGo = UnityEngine.Object.Instantiate(extractedPrefab);
                contentGo.name = extractedPrefab.name;
                bool hadRootCanvas = StripRootCanvasComponents(contentGo);
                contentGo.transform.SetParent(panelRect, false);
                contentGo.SetActive(true);
                if (hadRootCanvas && contentGo.TryGetComponent<RectTransform>(out RectTransform contentRect))
                {
                    contentRect.ResetToFullScreen();
                }

                GameObject allViewGo = new GameObject(UIStaticHelper.UIAllViewParentName);
                RectTransform allViewRect = allViewGo.GetOrAddComponent<RectTransform>();
                allViewRect.SetParent(panelRect, false);
                allViewRect.ResetToFullScreen();
                cdeTable.PanelSplitData.AllViewParent = allViewRect;

                GameObject allPopupGo = new GameObject(UIStaticHelper.UIAllPopupViewParentName);
                RectTransform allPopupRect = allPopupGo.GetOrAddComponent<RectTransform>();
                allPopupRect.SetParent(panelRect, false);
                allPopupRect.ResetToFullScreen();
                cdeTable.PanelSplitData.AllPopupViewParent = allPopupRect;

                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0)
                {
                    panelRoot.SetLayerRecursively(uiLayer);
                }

                MarkUnboundNodesIgnored(panelRoot);

                GameObject savedSource = PrefabUtility.SaveAsPrefabAsset(panelRoot, sourcePrefabPath, out bool saveOk);
                if (!saveOk || savedSource == null)
                {
                    Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: could not save '{sourcePrefabPath}'.");
                    return null;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(panelRoot);
            }

            AssetDatabase.ImportAsset(sourcePrefabPath, ImportAssetOptions.ForceSynchronousImport);
            UIBindCDETable sourceCde = AssetDatabase.LoadAssetAtPath<UIBindCDETable>(sourcePrefabPath);
            if (sourceCde == null || !RefreshBindings(sourceCde))
            {
                Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: RefreshBindings failed on '{sourcePrefabPath}'.");
                return null;
            }

            PrefabUtility.SavePrefabAsset(sourceCde.gameObject);
            if (!SplitPanelSource(sourceCde, tips: false))
            {
                Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: SplitPanelSource failed on '{sourcePrefabPath}'.");
                return null;
            }

            GameObject splitPanel = AssetDatabase.LoadAssetAtPath<GameObject>(panelPrefabPath);
            if (splitPanel == null)
            {
                Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: split panel missing at '{panelPrefabPath}'.");
                return null;
            }

            if (generateCode)
            {
                UIBindCDETable panelCde = splitPanel.GetComponent<UIBindCDETable>();
                if (panelCde == null || !GenerateCode(panelCde, refreshAssetDatabase: true, tips: false))
                {
                    Debug.LogError($"[YIUIEditorBuilder] ConvertExtractedPrefabToPanel failed: GenerateCode failed on '{panelPrefabPath}'.");
                    return null;
                }
            }

            return splitPanel;
        }

        private static string SanitizeIdentifier(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string stripped = Regex.Replace(raw.Trim(), NameUtility.NameRegex, string.Empty);
            return string.IsNullOrEmpty(stripped) ? string.Empty : NameUtility.ToFirstUpper(stripped);
        }

        private static string NormalizePanelName(string raw)
        {
            string clean = SanitizeIdentifier(raw);
            if (string.IsNullOrEmpty(clean))
            {
                return string.Empty;
            }

            if (clean.EndsWith(UIStaticHelper.UISource, StringComparison.Ordinal))
            {
                clean = clean.Substring(0, clean.Length - UIStaticHelper.UISource.Length);
            }

            if (!clean.EndsWith(UIStaticHelper.UIPanelName, StringComparison.Ordinal))
            {
                clean += UIStaticHelper.UIPanelName;
            }

            return clean;
        }

        private static bool StripRootCanvasComponents(GameObject root)
        {
            bool hadCanvas = false;
            GraphicRaycaster raycaster = root.GetComponent<GraphicRaycaster>();
            if (raycaster != null)
            {
                UnityEngine.Object.DestroyImmediate(raycaster);
            }

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                UnityEngine.Object.DestroyImmediate(scaler);
            }

            Canvas canvas = root.GetComponent<Canvas>();
            if (canvas != null)
            {
                hadCanvas = true;
                UnityEngine.Object.DestroyImmediate(canvas);
            }

            return hadCanvas;
        }

        private static bool MoveExtractedDependencies(string extractedPrefabPath, string cleanPkg, string extractedName)
        {
            string stagingRoot = ResolveStagingRoot(extractedPrefabPath);
            if (string.IsNullOrEmpty(stagingRoot))
            {
                return true;
            }

            string prefix = stagingRoot + "/";
            string commonPrefix = prefix + "Common/";
            string ownDirPrefix = Path.GetDirectoryName(extractedPrefabPath)?.Replace("\\", "/") + "/";
            string ownSpritesPrefix = ownDirPrefix + "Sprites/";
            string cleanSubfolder = SanitizeIdentifier(extractedName);
            if (string.IsNullOrEmpty(cleanSubfolder))
            {
                cleanSubfolder = "Extracted";
            }

            string[] deps = AssetDatabase.GetDependencies(extractedPrefabPath, true);
            for (int i = 0; i < deps.Length; i++)
            {
                string dep = deps[i].Replace("\\", "/");
                if (dep == extractedPrefabPath || !dep.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (AssetDatabase.IsValidFolder(dep))
                {
                    continue;
                }

                string ext = Path.GetExtension(dep);
                if (ext.Equals(".prefab", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".cs", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".dll", StringComparison.OrdinalIgnoreCase)
                    || ext.Equals(".asmdef", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string targetPath;
                if (dep.StartsWith(commonPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string relCommon = dep.Substring(commonPrefix.Length);
                    targetPath = $"{UIStaticHelper.UIProjectResPath}/_Common/Extracted/{relCommon}";
                }
                else if (dep.StartsWith(ownSpritesPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string relSprite = dep.Substring(ownSpritesPrefix.Length);
                    targetPath = $"{UIStaticHelper.UIProjectResPath}/{cleanPkg}/{UIStaticHelper.UISprites}/{cleanSubfolder}/{relSprite}";
                }
                else
                {
                    string relOwn = dep.StartsWith(ownDirPrefix, StringComparison.OrdinalIgnoreCase)
                        ? dep.Substring(ownDirPrefix.Length)
                        : dep.Substring(prefix.Length);
                    targetPath = $"{UIStaticHelper.UIProjectResPath}/{cleanPkg}/{UIStaticHelper.UISprites}/{cleanSubfolder}/{relOwn}";
                }

                if (dep.Equals(targetPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                EnsureAssetFolder(Path.GetDirectoryName(targetPath)?.Replace("\\", "/"));
                if (AssetDatabase.LoadMainAssetAtPath(targetPath) != null)
                {
                    continue;
                }

                string moveError = AssetDatabase.MoveAsset(dep, targetPath);
                if (!string.IsNullOrEmpty(moveError))
                {
                    Debug.LogError($"[YIUIEditorBuilder] Failed to move dependency '{dep}' -> '{targetPath}': {moveError}");
                    return false;
                }
            }

            return true;
        }

        private static string ResolveStagingRoot(string extractedPrefabPath)
        {
            if (extractedPrefabPath.StartsWith(UIStaticHelper.UIProjectResPath + "/", StringComparison.OrdinalIgnoreCase)
                || extractedPrefabPath.StartsWith("Assets/Res/", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            string prefabDir = Path.GetDirectoryName(extractedPrefabPath)?.Replace("\\", "/");
            if (string.IsNullOrEmpty(prefabDir))
            {
                return null;
            }

            string parentDir = Path.GetDirectoryName(prefabDir)?.Replace("\\", "/");
            if (string.IsNullOrEmpty(parentDir) || parentDir.Equals("Assets", StringComparison.OrdinalIgnoreCase))
            {
                return prefabDir;
            }

            return parentDir;
        }

        private static void EnsureAssetFolder(string assetFolderPath)
        {
            if (string.IsNullOrEmpty(assetFolderPath))
            {
                return;
            }

            string normalized = assetFolderPath.Replace("\\", "/").TrimEnd('/');
            if (AssetDatabase.IsValidFolder(normalized))
            {
                return;
            }

            string[] parts = normalized.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }

                current = next;
            }
        }

        private static bool ValidateCdeForNonInteractiveOperation(UIBindCDETable cde, bool requirePrefabAsset)
        {
            if (cde == null)
            {
                Debug.LogError("[YIUIEditorBuilder] UIBindCDETable is null.");
                return false;
            }

            if (UIOperationHelper.IsPlaying())
            {
                Debug.LogError($"[YIUIEditorBuilder] Cannot operate on '{cde.name}' while Editor is playing.");
                return false;
            }

            if (PrefabUtility.IsPartOfPrefabInstance(cde))
            {
                Debug.LogError($"[YIUIEditorBuilder] Cannot operate on prefab instance '{cde.name}'; pass the prefab asset or Prefab Stage root.");
                return false;
            }

            if (requirePrefabAsset && !PrefabUtility.IsPartOfPrefabAsset(cde))
            {
                Debug.LogError($"[YIUIEditorBuilder] '{cde.name}' must be a saved prefab asset under '{UIStaticHelper.UIProjectResPath}' before generating code.");
                return false;
            }

            return ValidateCdePrefabPath(cde);
        }

        private static bool ValidateCdePrefabPath(UIBindCDETable cde)
        {
            string prefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(cde);
            if (string.IsNullOrEmpty(prefabPath)
                || !prefabPath.Replace("\\", "/").Contains(UIStaticHelper.UIProjectResPath + "/"))
            {
                Debug.LogError(
                    $"[YIUIEditorBuilder] '{cde.name}' must be saved as a prefab under '{UIStaticHelper.UIProjectResPath}/<Pkg>/' (actual path: '{prefabPath}').");
                return false;
            }

            return true;
        }

        private static int MarkUnboundNodesIgnoredRecursive(Transform current, Transform root, ISet<Transform> keepBound)
        {
            if (current != root && current.GetComponent<UIBindCDETable>() != null)
            {
                return 0;
            }

            int markedCount = 0;
            UIMark[] existingMarks = current.GetComponents<UIMark>();
            bool hasExistingMark = existingMarks.Length > 0;
            bool ignoreChildren = false;
            for (int i = 0; i < existingMarks.Length; i++)
            {
                if (existingMarks[i] != null && existingMarks[i].IgnoreChild)
                {
                    ignoreChildren = true;
                    break;
                }
            }

            bool shouldKeep = keepBound != null && keepBound.Contains(current);
            if (!shouldKeep && !hasExistingMark && UIBindComponentTable.WouldAutoCollect(current))
            {
                UIMark mark = current.gameObject.AddComponent<UIMark>();
                mark.IgnoreSelf = true;
                EditorUtility.SetDirty(mark);
                markedCount++;
            }

            if (ignoreChildren)
            {
                return markedCount;
            }

            for (int i = 0; i < current.childCount; i++)
            {
                markedCount += MarkUnboundNodesIgnoredRecursive(current.GetChild(i), root, keepBound);
            }

            return markedCount;
        }
    }
}
#endif
