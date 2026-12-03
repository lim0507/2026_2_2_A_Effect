using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SkillTree.Traits.Editor
{
    [InitializeOnLoad]
    public static class TraitWorkbookImporter
    {
        public const string WorkbookAssetPath = "Assets/TraitTree/Data/Traits.xlsx";
        public const string CatalogAssetPath = "Assets/TraitTree/Data/TraitCatalog.asset";
        private const string PendingKey = "SkillTree.Traits.WorkbookImportPending";

        static TraitWorkbookImporter()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (SessionState.GetBool(PendingKey, false))
            {
                ScheduleImport();
            }
        }

        [MenuItem("Tools/Trait Tree/Open Workbook", false, 10)]
        private static void OpenWorkbook()
        {
            string path = GetProjectFilePath(WorkbookAssetPath);
            if (!File.Exists(path))
            {
                Debug.LogError($"[Trait Tree] Workbook is missing at {WorkbookAssetPath}.");
                return;
            }

            EditorUtility.OpenWithDefaultApp(path);
        }

        [MenuItem("Tools/Trait Tree/Import Workbook", false, 11)]
        private static void ImportFromMenu()
        {
            ScheduleImport();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.Log("[Trait Tree] Workbook import queued until Play Mode ends.");
            }
        }

        internal static void ScheduleImport()
        {
            // Session state survives a domain reload such as entering or exiting Play Mode.
            SessionState.SetBool(PendingKey, true);
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall -= FlushPendingImport;
                EditorApplication.delayCall += FlushPendingImport;
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(PendingKey, false))
            {
                ScheduleImport();
            }
        }

        private static void FlushPendingImport()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                ScheduleImport();
                return;
            }

            SessionState.SetBool(PendingKey, false);
            if (TryImport(out string message))
            {
                Debug.Log("[Trait Tree] " + message);
            }
            else
            {
                Debug.LogError("[Trait Tree] " + message);
            }
        }

        public static bool TryImport(out string message)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ScheduleImport();
                message = "Workbook import queued until Play Mode ends.";
                return false;
            }

            TraitCatalog catalog;
            try
            {
                string workbookPath = GetProjectFilePath(WorkbookAssetPath);
                if (!File.Exists(workbookPath))
                {
                    message = $"Workbook is missing at {WorkbookAssetPath}. The catalog is unchanged.";
                    return false;
                }

                TraitWorkbook workbook = TraitWorkbookReader.Read(workbookPath);
                var existing = AssetDatabase.LoadMainAssetAtPath(CatalogAssetPath);
                if (existing is TraitCatalog existingCatalog)
                {
                    catalog = existingCatalog;
                    ApplyWorkbook(workbook, catalog);
                    EditorUtility.SetDirty(catalog);
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }
                else if (existing == null && !File.Exists(GetProjectFilePath(CatalogAssetPath)))
                {
                    catalog = ScriptableObject.CreateInstance<TraitCatalog>();
                    ApplyWorkbook(workbook, catalog);
                    AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
                }
                else
                {
                    message = $"A different asset already occupies {CatalogAssetPath}.";
                    return false;
                }

                message = $"Imported {workbook.Traits.Count} traits and {workbook.StartingPoints} starting points.";
            }
            catch (Exception exception)
            {
                message = $"Could not import {WorkbookAssetPath}. {exception.Message}";
                return false;
            }

            if (!TraitSceneAuthoring.TrySyncCatalog(catalog, out string sceneMessage))
                Debug.LogWarning("[Trait Tree] " + sceneMessage);
            else if (!string.IsNullOrEmpty(sceneMessage))
                message += " " + sceneMessage;
            return true;
        }

        private static string GetProjectFilePath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath));
        }

        private static void ApplyWorkbook(TraitWorkbook workbook, TraitCatalog catalog)
        {
            catalog.StartingPoints = workbook.StartingPoints;
            catalog.BasePower = workbook.BasePower;
            catalog.BaseGuard = workbook.BaseGuard;
            catalog.BaseFocus = workbook.BaseFocus;
            catalog.BaseMobility = workbook.BaseMobility;
            catalog.BaseHarvest = workbook.BaseHarvest;
            catalog.Traits = workbook.Traits;
        }
    }

    internal sealed class TraitWorkbookPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (ContainsWorkbook(importedAssets) || ContainsWorkbook(movedAssets))
            {
                TraitWorkbookImporter.ScheduleImport();
            }
        }

        private static bool ContainsWorkbook(string[] paths)
        {
            foreach (string path in paths)
            {
                if (string.Equals(path, TraitWorkbookImporter.WorkbookAssetPath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
