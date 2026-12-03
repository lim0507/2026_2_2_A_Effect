#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using SkillTree.Garden;

namespace SkillTree.Garden.Editor
{
    /// <summary>Creates a lightweight botanical-garden level using built-in primitives only.</summary>
    public static class BotanicalGardenSceneBuilder
    {
        private const string Root = "Assets/Garden";
        private const string ScenePath = Root + "/Scenes/BotanicalGarden.unity";
        private const string MaterialFolder = Root + "/Materials";

        private static Material grass;
        private static Material soil;
        private static Material path;
        private static Material water;
        private static Material bark;
        private static Material leaves;
        private static Material leavesDark;
        private static Material flowerPink;
        private static Material flowerGold;
        private static Material fence;
        private static Material stone;
        private static Material playerMaterial;

        [MenuItem("Tools/Garden/Create Botanical Garden Scene", false, 40)]
        public static void CreateGardenScene()
        {
            BuildGardenScene();
        }

        /// <summary>Entry point for Unity's -executeMethod switch.</summary>
        public static void BuildBatch()
        {
            try
            {
                BuildGardenScene();
                AssetDatabase.SaveAssets();
                EditorApplication.Exit(0);
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static void BuildGardenScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Debug.Log("[Garden] The BotanicalGarden scene already exists at " + ScenePath + ".");
                return;
            }

            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolders();
            CreateMaterials();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject root = new GameObject("BotanicalGarden");
            CreateLighting(root.transform);
            CreateGround(root.transform);
            CreatePaths(root.transform);
            CreatePond(root.transform);
            CreateFlowerBeds(root.transform);
            CreateTrees(root.transform);
            CreateFurniture(root.transform);
            CreateFence(root.transform);
            CreateWelcomeSign(root.transform);
            CreatePlayer(root.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
            Debug.Log("[Garden] Created playable BotanicalGarden scene at " + ScenePath + ".");
        }

        private static void EnsureFolders()
        {
            EnsureFolder(Root);
            EnsureFolder(Root + "/Editor");
            EnsureFolder(Root + "/Scripts");
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(MaterialFolder);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[index]);
                current = next;
            }
        }

        private static void CreateMaterials()
        {
            grass = GetMaterial("Grass", new Color(0.19f, 0.43f, 0.18f), 0f, 0.08f);
            soil = GetMaterial("Soil", new Color(0.23f, 0.12f, 0.055f), 0f, 0.05f);
            path = GetMaterial("Path", new Color(0.51f, 0.39f, 0.24f), 0f, 0.15f);
            water = GetMaterial("Water", new Color(0.075f, 0.44f, 0.64f), 0.05f, 0.65f);
            bark = GetMaterial("Bark", new Color(0.27f, 0.12f, 0.045f), 0f, 0.18f);
            leaves = GetMaterial("Leaves", new Color(0.12f, 0.52f, 0.19f), 0f, 0.1f);
            leavesDark = GetMaterial("LeavesDark", new Color(0.055f, 0.27f, 0.09f), 0f, 0.08f);
            flowerPink = GetMaterial("FlowerPink", new Color(0.96f, 0.22f, 0.46f), 0f, 0.35f);
            flowerGold = GetMaterial("FlowerGold", new Color(1f, 0.73f, 0.08f), 0f, 0.35f);
            fence = GetMaterial("Fence", new Color(0.42f, 0.23f, 0.09f), 0f, 0.2f);
            stone = GetMaterial("Stone", new Color(0.35f, 0.38f, 0.37f), 0f, 0.22f);
            playerMaterial = GetMaterial("Player", new Color(0.24f, 0.55f, 0.9f), 0f, 0.28f);
        }

        private static Material GetMaterial(string name, Color color, float metallic, float smoothness)
        {
            string assetPath = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader == null) throw new System.InvalidOperationException("No compatible material shader was found.");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, assetPath);
            }

            material.color = color;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateLighting(Transform parent)
        {
            GameObject lighting = new GameObject("Lighting");
            lighting.transform.SetParent(parent);

            GameObject sun = new GameObject("Sun");
            sun.transform.SetParent(lighting.transform);
            sun.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.35f;
            light.color = new Color(1f, 0.94f, 0.8f);
            light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.66f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.48f, 0.32f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.16f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.72f, 0.82f, 0.75f);
            RenderSettings.fogDensity = 0.006f;
        }

        private static void CreateGround(Transform parent)
        {
            GameObject environment = new GameObject("Environment");
            environment.transform.SetParent(parent);
            CreatePrimitive(PrimitiveType.Plane, "Garden Lawn (80 x 60)", environment.transform, Vector3.zero, new Vector3(8f, 1f, 6f), grass);
        }

        private static void CreatePaths(Transform parent)
        {
            GameObject paths = new GameObject("Paths");
            paths.transform.SetParent(parent);
            CreatePrimitive(PrimitiveType.Cube, "North-South Garden Path", paths.transform, new Vector3(0f, 0.08f, 0f), new Vector3(4.5f, 0.16f, 52f), path);
            CreatePrimitive(PrimitiveType.Cube, "East-West Garden Path", paths.transform, new Vector3(0f, 0.09f, 1f), new Vector3(64f, 0.18f, 4.5f), path);
            CreatePrimitive(PrimitiveType.Cube, "Entrance Plaza", paths.transform, new Vector3(0f, 0.1f, -23f), new Vector3(16f, 0.2f, 9f), path);
            CreatePrimitive(PrimitiveType.Cube, "Pond Path", paths.transform, new Vector3(0f, 0.1f, 12f), new Vector3(18f, 0.2f, 3f), path);
        }

        private static void CreatePond(Transform parent)
        {
            GameObject pond = new GameObject("Pond");
            pond.transform.SetParent(parent);
            CreatePrimitive(PrimitiveType.Cube, "Water", pond.transform, new Vector3(0f, 0.045f, 20f), new Vector3(17f, 0.09f, 10f), water);
            CreatePrimitive(PrimitiveType.Cube, "Pond Edge North", pond.transform, new Vector3(0f, 0.16f, 25.3f), new Vector3(18f, 0.25f, 0.55f), stone);
            CreatePrimitive(PrimitiveType.Cube, "Pond Edge South", pond.transform, new Vector3(0f, 0.16f, 14.7f), new Vector3(18f, 0.25f, 0.55f), stone);
            CreatePrimitive(PrimitiveType.Cube, "Pond Edge West", pond.transform, new Vector3(-8.8f, 0.16f, 20f), new Vector3(0.55f, 0.25f, 10f), stone);
            CreatePrimitive(PrimitiveType.Cube, "Pond Edge East", pond.transform, new Vector3(8.8f, 0.16f, 20f), new Vector3(0.55f, 0.25f, 10f), stone);

            for (int index = 0; index < 8; index++)
            {
                float angle = index * Mathf.PI * 2f / 8f;
                Vector3 position = new Vector3(Mathf.Cos(angle) * 10.2f, 0.45f, 20f + Mathf.Sin(angle) * 6.4f);
                GameObject rock = CreatePrimitive(PrimitiveType.Sphere, "Pond Rock", pond.transform, position, Vector3.one * (0.5f + (index % 3) * 0.12f), stone);
                rock.transform.localScale = new Vector3(rock.transform.localScale.x * 1.4f, rock.transform.localScale.y * 0.7f, rock.transform.localScale.z);
            }
        }

        private static void CreateFlowerBeds(Transform parent)
        {
            GameObject beds = new GameObject("Flower Beds");
            beds.transform.SetParent(parent);
            CreateFlowerBed(beds.transform, "Rose Garden", new Vector3(22f, 0f, 12f), new Vector2(19f, 22f), flowerPink);
            CreateFlowerBed(beds.transform, "Golden Garden", new Vector3(-23f, 0f, 12f), new Vector2(19f, 22f), flowerGold);
            CreateFlowerBed(beds.transform, "Entrance Flowers", new Vector3(-15f, 0f, -22f), new Vector2(10f, 8f), flowerPink);
            CreateFlowerBed(beds.transform, "Entrance Flowers Right", new Vector3(15f, 0f, -22f), new Vector2(10f, 8f), flowerGold);
        }

        private static void CreateFlowerBed(Transform parent, string name, Vector3 center, Vector2 size, Material petalMaterial)
        {
            GameObject bed = new GameObject(name);
            bed.transform.SetParent(parent);
            bed.transform.localPosition = center;
            CreatePrimitive(PrimitiveType.Cube, "Soil", bed.transform, new Vector3(0f, 0.04f, 0f), new Vector3(size.x, 0.08f, size.y), soil);

            const float spacing = 2.1f;
            for (float x = -size.x * 0.42f; x <= size.x * 0.42f; x += spacing)
            {
                for (float z = -size.y * 0.42f; z <= size.y * 0.42f; z += spacing)
                {
                    float offset = Mathf.Sin(x * 2.4f + z) * 0.35f;
                    CreateFlower(bed.transform, new Vector3(x + offset, 0.08f, z), petalMaterial);
                }
            }
        }

        private static void CreateFlower(Transform parent, Vector3 localPosition, Material petalMaterial)
        {
            GameObject flower = new GameObject("Flower");
            flower.transform.SetParent(parent);
            flower.transform.localPosition = localPosition;
            CreatePrimitive(PrimitiveType.Cylinder, "Stem", flower.transform, new Vector3(0f, 0.34f, 0f), new Vector3(0.045f, 0.34f, 0.045f), leavesDark);
            for (int petal = 0; petal < 5; petal++)
            {
                float angle = petal * Mathf.PI * 2f / 5f;
                Vector3 position = new Vector3(Mathf.Cos(angle) * 0.13f, 0.72f, Mathf.Sin(angle) * 0.13f);
                CreatePrimitive(PrimitiveType.Sphere, "Petal", flower.transform, position, new Vector3(0.16f, 0.08f, 0.16f), petalMaterial);
            }
            CreatePrimitive(PrimitiveType.Sphere, "Center", flower.transform, new Vector3(0f, 0.73f, 0f), Vector3.one * 0.13f, flowerGold);
        }

        private static void CreateTrees(Transform parent)
        {
            GameObject trees = new GameObject("Trees and Shrubs");
            trees.transform.SetParent(parent);
            Vector3[] treePositions =
            {
                new(-34f, 0f, 23f), new(-29f, 0f, 14f), new(-33f, 0f, 3f), new(-28f, 0f, -9f), new(-34f, 0f, -19f),
                new(34f, 0f, 24f), new(29f, 0f, 14f), new(33f, 0f, 3f), new(28f, 0f, -10f), new(34f, 0f, -19f),
                new(-15f, 0f, 27f), new(15f, 0f, 27f)
            };

            for (int index = 0; index < treePositions.Length; index++)
                CreateTree(trees.transform, "Tree " + (index + 1), treePositions[index], 0.9f + (index % 3) * 0.12f);

            for (int index = 0; index < 12; index++)
            {
                float x = -35f + (index % 6) * 14f;
                float z = index < 6 ? 28f : -27f;
                CreateShrub(trees.transform, new Vector3(x, 0.45f, z), 0.7f + (index % 2) * 0.12f);
            }
        }

        private static void CreateTree(Transform parent, string name, Vector3 position, float scale)
        {
            GameObject tree = new GameObject(name);
            tree.transform.SetParent(parent);
            tree.transform.localPosition = position;
            CreatePrimitive(PrimitiveType.Cylinder, "Trunk", tree.transform, new Vector3(0f, 2f * scale, 0f), new Vector3(0.5f * scale, 2f * scale, 0.5f * scale), bark);
            CreatePrimitive(PrimitiveType.Sphere, "Canopy Lower", tree.transform, new Vector3(0f, 4.65f * scale, 0f), new Vector3(3.2f * scale, 2.6f * scale, 3.2f * scale), leavesDark);
            CreatePrimitive(PrimitiveType.Sphere, "Canopy Upper", tree.transform, new Vector3(-0.5f * scale, 6.4f * scale, 0.2f * scale), new Vector3(2.6f * scale, 2.5f * scale, 2.6f * scale), leaves);
            CreatePrimitive(PrimitiveType.Sphere, "Canopy Side", tree.transform, new Vector3(0.9f * scale, 5.45f * scale, -0.6f * scale), new Vector3(2.4f * scale, 2.15f * scale, 2.4f * scale), leaves);
        }

        private static void CreateShrub(Transform parent, Vector3 position, float scale)
        {
            CreatePrimitive(PrimitiveType.Sphere, "Shrub", parent, position, new Vector3(scale * 1.25f, scale, scale * 1.25f), leavesDark);
        }

        private static void CreateFurniture(Transform parent)
        {
            GameObject furniture = new GameObject("Furniture");
            furniture.transform.SetParent(parent);
            CreateBench(furniture.transform, new Vector3(-10f, 0f, 4f), 90f);
            CreateBench(furniture.transform, new Vector3(10f, 0f, 4f), -90f);
            CreateBench(furniture.transform, new Vector3(-11f, 0f, 26.5f), 90f);
            CreateBench(furniture.transform, new Vector3(11f, 0f, 26.5f), -90f);
            CreateLamp(furniture.transform, new Vector3(-3.7f, 0f, -10f));
            CreateLamp(furniture.transform, new Vector3(3.7f, 0f, -10f));
            CreateLamp(furniture.transform, new Vector3(-3.7f, 0f, 9f));
            CreateLamp(furniture.transform, new Vector3(3.7f, 0f, 9f));
        }

        private static void CreateBench(Transform parent, Vector3 position, float yaw)
        {
            GameObject bench = new GameObject("Garden Bench");
            bench.transform.SetParent(parent);
            bench.transform.localPosition = position;
            bench.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            CreatePrimitive(PrimitiveType.Cube, "Seat", bench.transform, new Vector3(0f, 0.75f, 0f), new Vector3(2.8f, 0.18f, 0.65f), fence);
            CreatePrimitive(PrimitiveType.Cube, "Back", bench.transform, new Vector3(0f, 1.35f, 0.27f), new Vector3(2.8f, 0.8f, 0.16f), fence);
            CreatePrimitive(PrimitiveType.Cylinder, "Leg Left", bench.transform, new Vector3(-1.05f, 0.36f, 0f), new Vector3(0.1f, 0.36f, 0.1f), stone);
            CreatePrimitive(PrimitiveType.Cylinder, "Leg Right", bench.transform, new Vector3(1.05f, 0.36f, 0f), new Vector3(0.1f, 0.36f, 0.1f), stone);
        }

        private static void CreateLamp(Transform parent, Vector3 position)
        {
            GameObject lamp = new GameObject("Garden Lamp");
            lamp.transform.SetParent(parent);
            lamp.transform.localPosition = position;
            CreatePrimitive(PrimitiveType.Cylinder, "Post", lamp.transform, new Vector3(0f, 1.7f, 0f), new Vector3(0.08f, 1.7f, 0.08f), fence);
            GameObject globe = CreatePrimitive(PrimitiveType.Sphere, "Warm Light", lamp.transform, new Vector3(0f, 3.45f, 0f), Vector3.one * 0.32f, flowerGold);
            Light point = globe.AddComponent<Light>();
            point.type = LightType.Point;
            point.range = 8f;
            point.intensity = 2.2f;
            point.color = new Color(1f, 0.78f, 0.38f);
        }

        private static void CreateFence(Transform parent)
        {
            GameObject boundary = new GameObject("Boundary Fence");
            boundary.transform.SetParent(parent);
            CreateFenceRun(boundary.transform, new Vector3(-38f, 0f, 29f), new Vector3(38f, 0f, 29f));
            CreateFenceRun(boundary.transform, new Vector3(-38f, 0f, -29f), new Vector3(-7f, 0f, -29f));
            CreateFenceRun(boundary.transform, new Vector3(7f, 0f, -29f), new Vector3(38f, 0f, -29f));
            CreateFenceRun(boundary.transform, new Vector3(-38f, 0f, -29f), new Vector3(-38f, 0f, 29f));
            CreateFenceRun(boundary.transform, new Vector3(38f, 0f, -29f), new Vector3(38f, 0f, 29f));
        }

        private static void CreateFenceRun(Transform parent, Vector3 from, Vector3 to)
        {
            GameObject run = new GameObject("Fence Run");
            run.transform.SetParent(parent);
            Vector3 direction = to - from;
            float length = direction.magnitude;
            Vector3 midpoint = (from + to) * 0.5f;
            bool horizontal = Mathf.Abs(direction.x) > Mathf.Abs(direction.z);
            Vector3 railScale = horizontal ? new Vector3(length, 0.14f, 0.14f) : new Vector3(0.14f, 0.14f, length);
            CreatePrimitive(PrimitiveType.Cube, "Lower Rail", run.transform, new Vector3(midpoint.x, 0.8f, midpoint.z), railScale, fence);
            CreatePrimitive(PrimitiveType.Cube, "Upper Rail", run.transform, new Vector3(midpoint.x, 1.55f, midpoint.z), railScale, fence);

            int posts = Mathf.CeilToInt(length / 4f);
            for (int index = 0; index <= posts; index++)
            {
                Vector3 position = Vector3.Lerp(from, to, index / (float)posts);
                CreatePrimitive(PrimitiveType.Cylinder, "Fence Post", run.transform, new Vector3(position.x, 1.2f, position.z), new Vector3(0.12f, 1.2f, 0.12f), fence);
            }
        }

        private static void CreateWelcomeSign(Transform parent)
        {
            GameObject sign = new GameObject("Welcome Sign");
            sign.transform.SetParent(parent);
            sign.transform.localPosition = new Vector3(0f, 0f, -28.2f);
            CreatePrimitive(PrimitiveType.Cube, "Sign Board", sign.transform, new Vector3(0f, 2.3f, 0f), new Vector3(6.5f, 2.2f, 0.2f), fence);
            CreatePrimitive(PrimitiveType.Cylinder, "Left Post", sign.transform, new Vector3(-2.4f, 1.05f, 0f), new Vector3(0.15f, 1.05f, 0.15f), bark);
            CreatePrimitive(PrimitiveType.Cylinder, "Right Post", sign.transform, new Vector3(2.4f, 1.05f, 0f), new Vector3(0.15f, 1.05f, 0.15f), bark);
            GameObject caption = new GameObject("Caption");
            caption.transform.SetParent(sign.transform);
            caption.transform.localPosition = new Vector3(0f, 2.35f, -0.12f);
            TextMesh text = caption.AddComponent<TextMesh>();
            text.text = "BOTANICAL GARDEN\nWASD / Arrow keys: Move   Shift: Run   Space: Jump";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = 0.17f;
            text.fontSize = 42;
            text.color = new Color(1f, 0.95f, 0.7f);
        }

        private static void CreatePlayer(Transform parent)
        {
            GameObject player = new GameObject("GardenPlayer");
            player.transform.SetParent(parent);
            player.transform.localPosition = new Vector3(0f, 0.35f, -22f);
            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.3f;

            GameObject body = CreatePrimitive(PrimitiveType.Capsule, "Player Visual", player.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), playerMaterial);
            Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject pivot = new GameObject("Camera Pivot");
            pivot.transform.SetParent(player.transform);
            pivot.transform.localPosition = new Vector3(0f, 1.45f, 0f);
            pivot.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.transform.SetParent(pivot.transform);
            cameraObject.transform.localPosition = new Vector3(0f, 1.15f, -5.5f);
            cameraObject.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.fieldOfView = 65f;
            cameraObject.AddComponent<AudioListener>();

            GardenPlayerController playerController = player.AddComponent<GardenPlayerController>();
            playerController.Configure(pivot.transform, camera);
        }

        private static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject instance = GameObject.CreatePrimitive(type);
            instance.name = name;
            instance.transform.SetParent(parent);
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = localScale;
            Renderer renderer = instance.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return instance;
        }

        private static void AddToBuildSettings()
        {
            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            for (int index = 0; index < current.Length; index++)
                if (current[index].path == ScenePath) return;

            EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[current.Length + 1];
            current.CopyTo(updated, 0);
            updated[current.Length] = new EditorBuildSettingsScene(ScenePath, true);
            EditorBuildSettings.scenes = updated;
        }
    }
}
#endif
