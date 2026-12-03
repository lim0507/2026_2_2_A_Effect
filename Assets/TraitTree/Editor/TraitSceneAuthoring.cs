using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using Object = UnityEngine.Object;

namespace SkillTree.Traits.Editor
{
    /// <summary>Installs the serialized UI once and synchronizes data-managed nodes in Edit Mode.</summary>
    public static class TraitSceneAuthoring
    {
        public const string ScenePath = "Assets/TraitTree/Scenes/Trait Atlas.unity";
        public const string UiPrefabPath = "Assets/TraitTree/Scenes/Trait Atlas UI.prefab";
        public const string RoundedSpritePath = "Assets/TraitTree/Scenes/Trait Atlas Rounded.png";

        private static TraitCatalog deferredCatalog;

        [MenuItem("Tools/Trait Tree/Sync Scene UI", false, 12)]
        private static void SyncFromMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath) == null)
            {
                Debug.LogWarning("[Trait Tree] The Trait Atlas UI prefab is missing.");
                return;
            }

            if (!TrySyncCatalog(null, out string message))
                Debug.LogWarning("[Trait Tree] " + message);
            else if (!string.IsNullOrEmpty(message))
                Debug.Log("[Trait Tree] " + message);
        }

        [MenuItem("Tools/Trait Tree/Sync Scene UI", true)]
        private static bool CanSyncFromMenu() => !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>
        /// Refresh the prefab for the supplied workbook catalog, or honor its current binding
        /// for a manual refresh. Open scenes and their unsaved edits are left alone.
        /// </summary>
        public static bool TrySyncCatalog(TraitCatalog changedCatalog, out string message)
        {
            message = string.Empty;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath);
            if (prefab == null) return true;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                message = "Scene UI synchronization is available in Edit Mode.";
                return false;
            }

            if (!prefab.TryGetComponent(out TraitTreeView prefabView) || ReadCatalog(prefabView) == null)
            {
                message = "Assign a Trait Catalog on the Trait Atlas UI prefab before syncing.";
                return false;
            }

            if (changedCatalog != null && ReadCatalog(prefabView) != changedCatalog) return true;

            if (PrefabStageUtility.GetCurrentPrefabStage()?.assetPath == UiPrefabPath)
            {
                deferredCatalog = changedCatalog;
                PrefabStage.prefabStageClosing -= OnPrefabStageClosing;
                PrefabStage.prefabStageClosing += OnPrefabStageClosing;
                message = "Scene UI synchronization will run when you leave Prefab Mode.";
                return true;
            }

            GameObject contents = null;
            try
            {
                contents = PrefabUtility.LoadPrefabContents(UiPrefabPath);
                TraitTreeView view = contents.GetComponent<TraitTreeView>();
                TraitCatalog catalog = ReadCatalog(view);
                if (!view.SyncSceneUI(catalog))
                {
                    if (changedCatalog == null) message = "The Scene UI is already up to date.";
                    return true;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, UiPrefabPath, out bool saved);
                if (!saved) throw new IOException("Unity could not save the Trait Atlas UI prefab.");
                message = "Updated the preplaced scene UI.";
                return true;
            }
            catch (Exception exception)
            {
                message = "Could not synchronize the Scene UI. " + exception.Message;
                return false;
            }
            finally
            {
                if (contents != null) PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void OnPrefabStageClosing(PrefabStage stage)
        {
            if (stage.assetPath != UiPrefabPath) return;

            PrefabStage.prefabStageClosing -= OnPrefabStageClosing;
            TraitCatalog catalog = deferredCatalog;
            deferredCatalog = null;
            EditorApplication.delayCall += () =>
            {
                if (!TrySyncCatalog(catalog, out string message))
                    Debug.LogWarning("[Trait Tree] " + message);
                else if (!string.IsNullOrEmpty(message))
                    Debug.Log("[Trait Tree] " + message);
            };
        }

        /// <summary>Unity batch entry point to migrate the original demo scene.</summary>
        public static void BakeScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before baking the Trait Atlas scene.");
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Leave Prefab Mode before baking the Trait Atlas scene.");
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
                throw new FileNotFoundException("The Trait Atlas scene is missing.", ScenePath);

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            Scene previouslyActive = SceneManager.GetActiveScene();
            bool openedByBake = !scene.IsValid() || !scene.isLoaded;
            if (!openedByBake && scene.isDirty)
                throw new InvalidOperationException("Save the Trait Atlas scene before baking it.");

            if (openedByBake) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            try
            {
                TraitTreeView[] views = FindInScene<TraitTreeView>(scene);
                if (views.Length != 1)
                    throw new InvalidOperationException("Expected exactly one TraitTreeView in the Trait Atlas scene.");
                TraitTreeView view = views[0];
                TraitCatalog catalog = ReadCatalog(view);
                if (catalog == null) throw new InvalidOperationException("The Trait Atlas view has no catalog.");

                bool installed = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(view.gameObject) == UiPrefabPath;
                if (!installed && !IsLegacyStub(view))
                    throw new InvalidOperationException("The scene view has extra objects or components. Migrate it manually to preserve those edits.");

                // Use the target scene for temporary authoring objects so any other open
                // scene stays clean, then restore the caller's active scene below.
                if (!SceneManager.SetActiveScene(scene))
                    throw new InvalidOperationException("Unity could not activate the Trait Atlas scene for baking.");
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UiPrefabPath);
                if (prefab == null) prefab = CreateUiPrefab(catalog);
                if (!prefab.TryGetComponent(out TraitTreeView prefabView) || ReadCatalog(prefabView) != catalog)
                    throw new InvalidOperationException("The preplaced UI prefab must use the scene's Trait Catalog.");

                if (!installed) ReplaceStub(scene, view, prefab);
                bool addedEventSystem = EnsureEventSystem(scene);

                if (!installed || addedEventSystem)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new IOException("Unity could not save the Trait Atlas scene.");
                }
                Debug.Log("[Trait Tree] The scene now contains the preplaced Trait Atlas UI and input system.");
            }
            finally
            {
                if (previouslyActive.IsValid() && previouslyActive.isLoaded && previouslyActive != scene)
                    SceneManager.SetActiveScene(previouslyActive);
                if (openedByBake) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool IsLegacyStub(TraitTreeView view) =>
            view.gameObject.name == "Trait Atlas" &&
            view.transform.childCount == 0 &&
            view.GetComponents<Component>().Length == 2 &&
            !PrefabUtility.IsPartOfPrefabInstance(view.gameObject);

        private static TraitCatalog ReadCatalog(TraitTreeView view) =>
            new SerializedObject(view).FindProperty("catalog")?.objectReferenceValue as TraitCatalog;

        private static T[] FindInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void ReplaceStub(Scene scene, TraitTreeView view, GameObject prefab)
        {
            Transform previous = view.transform;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            Transform next = instance.transform;
            next.SetParent(previous.parent, false);
            next.SetLocalPositionAndRotation(previous.localPosition, previous.localRotation);
            next.localScale = previous.localScale;
            next.SetSiblingIndex(previous.GetSiblingIndex());
            instance.SetActive(view.gameObject.activeSelf);
            PrefabUtility.RecordPrefabInstancePropertyModifications(next);
            Object.DestroyImmediate(view.gameObject);
        }

        private static bool EnsureEventSystem(Scene scene)
        {
            if (FindInScene<EventSystem>(scene).Length != 0) return false;
            var input = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            // The Input System assigns its package asset via Reset in the editor,
            // and supplies default actions on enable if none could be serialized.
            input.AddComponent<InputSystemUIInputModule>();
#elif ENABLE_LEGACY_INPUT_MANAGER
            input.AddComponent<StandaloneInputModule>();
#endif
            return true;
        }

        private static GameObject CreateUiPrefab(TraitCatalog catalog)
        {
            Sprite rounded = GetOrCreateRoundedSprite();
            var temporary = new GameObject("Trait Atlas UI", typeof(TraitTreeView));
            try
            {
                temporary.GetComponent<TraitTreeView>().BuildSceneUI(catalog, rounded);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporary, UiPrefabPath, out bool saved);
                if (!saved || prefab == null) throw new IOException("Unity could not create the Trait Atlas UI prefab.");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(temporary);
            }
        }

        private static Sprite GetOrCreateRoundedSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
            if (existing != null) return existing;

            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RoundedSpritePath));
            if (File.Exists(path)) throw new IOException("An asset already occupies " + RoundedSpritePath);

            const int side = 24;
            const int radius = 8;
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[side * side];
                for (int y = 0; y < side; y++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        float dx = Mathf.Max(radius - (x + 0.5f), (x + 0.5f) - (side - radius), 0);
                        float dy = Mathf.Max(radius - (y + 0.5f), (y + 0.5f) - (side - radius), 0);
                        byte alpha = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(radius + 0.4f - Mathf.Sqrt(dx * dx + dy * dy)));
                        pixels[y * side + x] = new Color32(255, 255, 255, alpha);
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(RoundedSpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(RoundedSpritePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.spriteBorder = new Vector4(radius, radius, radius, radius);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath)
                ?? throw new IOException("Unity could not import the rounded UI sprite.");
        }
    }
}
