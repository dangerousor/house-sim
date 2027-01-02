using System;
using System.Linq;
using HouseSim.Presentation;
using HouseSim.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static HouseSim.EditorTools.ApartmentKit;
using static HouseSim.Simulation.ApartmentLayout;

namespace HouseSim.EditorTools
{
    public static class ApartmentScene
    {
        public const string ScenePath = "Assets/HouseSim/Scenes/Apartment01.unity";

        [MenuItem("House Sim/Open or create Apartment 01")]
        public static void OpenOrCreate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorSceneManager.sceneCount != 1 || EditorSceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save changes and return to idle Edit Mode first.");
            if (System.IO.File.Exists(ScenePath))
            {
                if (EditorSceneManager.GetActiveScene().path != ScenePath)
                    EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildEmpty();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Apartment scene could not be saved");
        }

        public static void BuildEmpty()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.rootCount != 0 || scene.path.Length != 0 || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Only build in an empty, unsaved scene");
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                throw new InvalidOperationException("URP required");
            BuildGenerated();
            Group(null, "ManualDetails");
            AssetDatabase.SaveAssets();
        }

        public static void RefreshGeneratedInOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Return to idle Edit Mode first.");
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorSceneManager.sceneCount != 1 || scene.path != ScenePath || scene.isDirty)
                throw new InvalidOperationException($"Open only {ScenePath} and save changes before refreshing generated content.");
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                throw new InvalidOperationException("URP required");

            bool hasManualDetails = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "Apartment01" || root.name == "Player")
                    UnityEngine.Object.DestroyImmediate(root);
                else if (root.name == "ManualDetails")
                    hasManualDetails = true;
            }

            BuildGenerated();
            if (!hasManualDetails)
                Group(null, "ManualDetails");
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Apartment scene could not be saved");
        }

        private static void BuildGenerated()
        {
            PrepareMaterials();
            var generated = Group(null, "Apartment01");
            ApartmentShell.Build(Group(generated, "Architecture"));
            Services(Group(generated, "RoughIns"));
            var bathroom = Group(generated, "SamplePreview");
            BuildVanity(bathroom);
            Targets(bathroom);
            DressSample(bathroom);
            ApartmentShell.BuildSample(bathroom);
            foreach (var renderer in bathroom.GetComponentsInChildren<MeshRenderer>())
            {
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, 0);
                renderer.receiveGI = ReceiveGI.LightProbes;
            }
            bathroom.gameObject.SetActive(false);
            Player(bathroom.gameObject);
            ApartmentLighting.Build(Group(generated, "Daylight"));
        }

        private static void BuildVanity(Transform parent)
        {
            const string path = Art + "/Models/Vanity.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab)
                throw new InvalidOperationException("Import the vanity first");
            PlanRect bounds = Vanity.Bounds;
            var anchor = Group(parent, Vanity.Id);
            anchor.position = new Vector3(bounds.West, 0, bounds.CenterZ) / 1000f;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, anchor);
            model.transform.localRotation = Quaternion.Euler(0, 180, 0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            var meshes = model.GetComponentsInChildren<MeshRenderer>();
            var extent = meshes[0].bounds;
            foreach (var mesh in meshes)
            {
                extent.Encapsulate(mesh.bounds);
                var materials = mesh.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                    materials[index] = Finish(materials[index].name);
                mesh.sharedMaterials = materials;
                SetStatic(mesh);
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
            }
            if (Mathf.Abs(extent.max.x - bounds.East / 1000f) > .005f ||
                Mathf.Abs(extent.size.x - bounds.WidthMm / 1000f) > .08f ||
                Mathf.Abs(extent.size.z - bounds.DepthMm / 1000f) > .04f)
                throw new InvalidOperationException($"Check imported cabinet scale: {extent.size}");
            var collider = anchor.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(bounds.WidthMm / 2000f, .56f, 0);
            collider.size = new Vector3(bounds.WidthMm / 1000f, .58f, bounds.DepthMm / 1000f);
        }

        private static void Targets(Transform parent)
        {
            var grid = Group(parent, "WestGrid");
            grid.position = new Vector3(Tiles.WestMm, Tiles.BottomMm, Tiles.SouthMm) / 1000f;
            grid.rotation = Quaternion.Euler(0, -90, 0);
            const int size = TileGridDefinition.SizeMm;
            const int width = TileGridDefinition.Columns * size;
            const int height = TileGridDefinition.Rows * size;
            Box(grid, "Adhesive", "Joint", -4, -4, -7, width + 8, height + 8, 7, false);
            for (int row = 0; row < TileGridDefinition.Rows; row++)
            {
                for (int column = 0; column < TileGridDefinition.Columns; column++)
                {
                    var tile = Box(grid, $"Sample_{column}_{row}", "Tile", column * size + 2, row * size + 2,
                        -18, size - 4, size - 4, 11);
                    tile.AddComponent<TileCell>().Initialize(column, row);
                }
            }
            for (int column = 1; column < TileGridDefinition.Columns; column++)
            {
                Box(grid, "Spacer", "Cap", column * size - 16, size - 2, -20, 32, 4, 5, false);
                Box(grid, "Spacer", "Cap", column * size - 2, size - 16, -20, 4, 32, 5, false);
            }
            Box(grid, "Gauge", "Cap", -100, -1, -2, 95, 3, 2, false);
            Box(grid, "Plumb", "Cap", -2, height, -2, 3, 140, 2, false);
        }

        private static void Services(Transform root)
        {
            foreach (var outlet in ServicePoints.Outlets)
            {
                var bounds = outlet.Bounds;
                var pipe = Group(root, outlet.Id);
                pipe.position = new Vector3(bounds.CenterX, 0, bounds.CenterZ) / 1000f;
                float diameter = bounds.WidthMm / 1000f;
                float height = diameter > .1f ? .145f : .091f;
                Ring(pipe, "Pipe", diameter, 0, height);
                Ring(pipe, "Joint", diameter + .045f, 0, .014f);
                Ring(pipe, "Cap", diameter + .008f, height - .022f, .026f);
                Ring(pipe, "Graphite", diameter * .48f, height + .004f, .003f);
            }
            foreach (var room in Rooms.Where(item => item.Id != "Balcony"))
            {
                PlanRect section = room.Parts.OrderByDescending(part => part.WidthMm * part.DepthMm).First();
                var pendant = Group(root, room.Id + "LightPoint");
                pendant.position = new Vector3(section.CenterX, 0, section.CenterZ) / 1000f;
                int ceilingMm = HeightMm;
                foreach (var drop in ApartmentStructure.Soffits)
                    if (drop.Bounds.Contains(section.CenterX, section.CenterZ))
                        ceilingMm = ApartmentStructure.SoffitBottomMm;
                foreach (var beam in ApartmentStructure.Beams)
                    if (beam.Bounds.Contains(section.CenterX, section.CenterZ))
                        ceilingMm = Math.Min(ceilingMm, beam.BottomMm);
                float ceiling = ceilingMm / 1000f;
                Ring(pendant, "Graphite", .095f, ceiling - .022f, .022f);
                Ring(pendant, "Graphite", .008f, ceiling - .24f, .22f);
                Ring(pendant, "Pipe", .046f, ceiling - .30f, .065f);
            }
            foreach (var opening in Openings.Where(item => item.Kind == OpeningKind.Door))
            {
                if (!opening.AlongX)
                    continue;
                int east = opening.Bounds.East;
                int wallEnd = Walls.Where(segment => segment.Bounds.West == east && segment.Bounds.South == opening.Bounds.South)
                    .Select(segment => segment.Bounds.WidthMm).FirstOrDefault();
                if (wallEnd >= 200)
                    ServiceBox(root, east + 105, opening.Bounds.South, 1250);
            }
            ServiceBox(root, BasinPartition.East - 160, BasinPartition.South, 310);
        }

        public static void DressSample(Transform bathroom)
        {
            if (bathroom.Find("TilingKit"))
                return;
            var kit = Group(bathroom, "TilingKit");
            kit.localPosition = new Vector3(Tiles.WestMm + 28, 0, Tiles.SouthMm + 430) / 1000f;
            const int size = TileGridDefinition.SizeMm;
            for (int index = 0; index < 7; index++)
            {
                Box(kit, $"Spare{index}", "Tile", index % 3 * 3, index * 13, index % 2 * 4, size, 11, size, false);
                if (index < 6)
                    Box(kit, "Packing", "Joint", 5, index * 13 + 11, 5, size - 8, 2, size - 8, false);
            }
            var stack = kit.gameObject.AddComponent<BoxCollider>();
            stack.center = new Vector3(.155f, .045f, .15f);
            stack.size = new Vector3(.31f, .09f, .31f);
            var floatTool = Group(kit, "NotchedFloat");
            floatTool.localPosition = new Vector3(.15f, .09f, .15f);
            floatTool.localRotation = Quaternion.Euler(0, -14, 0);
            Box(floatTool, "Blade", "Steel", -59, 0, -131, 114, 3, 262, false);
            for (int index = 0; index < 20; index++)
                Box(floatTool, "Tooth", "Steel", 55, 0, -128 + index * 13, 9, 3, 7, false);
            foreach (int end in new[] { -76, 60 })
            {
                Box(floatTool, "Post", "Steel", -9, 3, end, 18, 64, 16, false);
                Box(floatTool, "Stop", "Cap", -23, 45, end, 46, 41, 16, false);
            }
            Box(floatTool, "Grip", "Graphite", -17, 49, -60, 34, 31, 120, false);
            Box(kit, "ChalkLine", "Cap", -28, 895, -546, 2, 3, 1110, false);
            Box(kit, "PlumbMark", "Cap", -28, 608, -460, 2, 474, 3, false);
        }

        private static void ServiceBox(Transform parent, int center, int face, int bottom)
        {
            Box(parent, "BackBox", "Cap", center - 43, bottom, face - 8, 86, 86, 8, false);
            Box(parent, "Recess", "Graphite", center - 36, bottom + 7, face - 9, 72, 72, 2, false);
            Box(parent, "Chalk", "Joint", center - 70, bottom - 3, face - 2, 140, 2, 2, false);
        }

        private static GameObject Ring(Transform parent, string finish, float diameter, float bottom, float height)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = finish;
            ring.transform.SetParent(parent, false);
            ring.transform.localScale = new Vector3(diameter, height / 2, diameter);
            ring.transform.localPosition = Vector3.up * (bottom + height / 2);
            UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
            var mesh = ring.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = Finish(finish);
            SetStatic(mesh);
            return ring;
        }

        private static void Player(GameObject sample)
        {
            var player = new GameObject("Player");
            player.layer = LayerMask.NameToLayer("Ignore Raycast");
            var entrance = Openings.Single(item => item.Kind == OpeningKind.Entrance).Bounds;
            player.transform.position = new Vector3(entrance.CenterX, 0, entrance.South - 720) / 1000f;
            player.transform.rotation = Quaternion.Euler(0, -110, 0);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = .21f;
            controller.skinWidth = .02f;
            controller.center = Vector3.up * (controller.height * .5f + controller.skinWidth);
            controller.stepOffset = .04f;
            controller.minMoveDistance = 0;
            var eye = Group(player.transform, "Eye").gameObject.AddComponent<Camera>();
            eye.gameObject.AddComponent<AudioListener>();
            eye.transform.localPosition = Vector3.up * 1.65f;
            eye.transform.localRotation = Quaternion.Euler(6, 0, 0);
            eye.tag = "MainCamera";
            eye.fieldOfView = 65;
            eye.nearClipPlane = .025f;
            eye.farClipPlane = 120;
            eye.GetUniversalAdditionalCameraData().renderShadows = true;
            var torch = Group(eye.transform, "Torch").gameObject.AddComponent<Light>();
            torch.transform.localPosition = new Vector3(.06f, -.08f, .04f);
            torch.type = LightType.Spot;
            torch.spotAngle = 51;
            torch.innerSpotAngle = 21;
            torch.range = 5;
            torch.intensity = 2.4f;
            torch.shadows = LightShadows.Hard;
            torch.shadowNearPlane = .05f;
            torch.shadowBias = .02f;
            torch.enabled = false;
            player.AddComponent<FloorPlan>().BindSample(sample);
            BindWorksite(player, sample);
            player.AddComponent<SiteWalker>();
            player.AddComponent<SiteFocus>();
        }

        public static void BindWorksite(GameObject player, GameObject sample)
        {
            if (player.GetComponent<SiteRuntime>())
                return;
            var tiles = sample.GetComponentsInChildren<TileCell>(true);
            if (tiles.Length != TileGridDefinition.Columns * TileGridDefinition.Rows)
                throw new InvalidOperationException("Expected one complete west wall grid.");
            var grid = Group(sample.transform.parent, "InstalledTiles");
            foreach (var tile in tiles)
            {
                tile.transform.SetParent(grid, true);
                tile.gameObject.SetActive(false);
            }
            player.AddComponent<SiteRuntime>().BindTiles(tiles);
        }
    }
}
