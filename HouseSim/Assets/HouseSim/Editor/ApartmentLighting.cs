using HouseSim.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static HouseSim.EditorTools.ApartmentKit;
using static HouseSim.Simulation.ApartmentLayout;

namespace HouseSim.EditorTools
{
    internal static class ApartmentLighting
    {
        public static void Build(Transform root)
        {
            const string settingsPath = Art + "/Daylight.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if (!settings)
            {
                settings = new LightingSettings
                {
                    autoGenerate = false,
                    realtimeGI = false,
                    bakedGI = true,
                    lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                    lightmapResolution = 24,
                    lightmapMaxSize = 1024,
                    lightmapPadding = 3,
                    directSampleCount = 96,
                    indirectSampleCount = 128,
                    environmentSampleCount = 64,
                    maxBounces = 4,
                    minBounces = 2,
                    indirectScale = 1.45f,
                    ao = true,
                    aoMaxDistance = .47f,
                    aoExponentIndirect = 1.15f,
                    directionalityMode = LightmapsMode.NonDirectional,
                    filteringMode = LightingSettings.FilterMode.Auto
                };
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            Lightmapping.lightingSettings = settings;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.66f, .76f, .89f);
            RenderSettings.ambientEquatorColor = new Color(.44f, .51f, .56f);
            RenderSettings.ambientGroundColor = new Color(.3f, .29f, .26f);
            RenderSettings.reflectionIntensity = .75f;
            var sun = Group(root, "SouthSun").gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Baked;
            sun.transform.rotation = Quaternion.Euler(21, -19, 0);
            sun.color = new Color(1f, .91f, .79f);
            sun.intensity = 3.8f;
            sun.shadows = LightShadows.Soft;
            sun.shadowAngle = 2;
            RenderSettings.sun = sun;

            foreach (var opening in Openings)
            {
                if (opening.Kind != OpeningKind.Window && opening.Kind != OpeningKind.Frosted &&
                    opening.Kind != OpeningKind.BalconyDoor)
                    continue;
                var bounds = opening.Bounds;
                bool fromSouth = bounds.CenterZ < 3000;
                var inward = !opening.AlongX ? Vector3.right : fromSouth ? Vector3.forward : Vector3.back;
                var portal = Group(root, opening.Id + "Sky").gameObject.AddComponent<Light>();
                portal.type = LightType.Rectangle;
                portal.lightmapBakeType = LightmapBakeType.Baked;
                portal.transform.position = new Vector3(bounds.CenterX, opening.BottomMm + opening.HeightMm / 2,
                    bounds.CenterZ) / 1000f + inward * .086f;
                portal.transform.rotation = Quaternion.LookRotation(inward);
                portal.areaSize = new Vector2(opening.WidthMm - 120, opening.HeightMm - 150) / 1000f;
                portal.range = 7;
                portal.intensity = opening.Kind == OpeningKind.Frosted ? 8.7f : 3.4f;
                portal.color = fromSouth ? new Color(.91f, .95f, 1) : new Color(.85f, .93f, 1);
                portal.shadows = LightShadows.Soft;
            }

            // 独立样板不参与毛坯烘焙，打开时从卫生间内的探针取光。
            var samples = new System.Collections.Generic.List<Vector3>();
            foreach (var part in System.Array.Find(Rooms, room => room.Id == "BathroomB").Parts)
                foreach (int x in new[] { part.West + 120, part.CenterX, part.East - 120 })
                    foreach (int z in new[] { part.South + 120, part.North - 120 })
                        foreach (int y in new[] { 250, 1050, 2050 })
                            samples.Add(new Vector3(x, y, z) / 1000f);
            Group(root, "SampleLighting").gameObject.AddComponent<LightProbeGroup>().probePositions = samples.ToArray();
            Reflection(root, "BathroomBProbe", new Vector3(1.17f, 1.35f, 6.8f), new Vector3(2.25f, 2.8f, 3.3f));
            Reflection(root, "ApartmentProbe", new Vector3(8.4f, 1.38f, 5), new Vector3(20, 3.5f, 14));
            const string profilePath = Art + "/Interior.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
                var tone = profile.Add<Tonemapping>();
                tone.mode.Override(TonemappingMode.Neutral);
                AssetDatabase.AddObjectToAsset(tone, profile);
                var grading = profile.Add<ColorAdjustments>();
                grading.postExposure.Override(.48f);
                AssetDatabase.AddObjectToAsset(grading, profile);
                EditorUtility.SetDirty(profile);
            }
            var volume = Group(root, "Interior").gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            Camera.main.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            City(Group(root, "Exterior"));
        }

        private static void Reflection(Transform parent, string name, Vector3 center, Vector3 extent)
        {
            var reflection = Group(parent, name).gameObject.AddComponent<ReflectionProbe>();
            reflection.transform.position = center;
            reflection.mode = ReflectionProbeMode.Baked;
            reflection.resolution = 128;
            reflection.size = extent;
            reflection.importance = extent.x < 4 ? 2 : 1;
            reflection.boxProjection = true;
            reflection.farClipPlane = 120;
        }

        private static void City(Transform root)
        {
            const string skyPath = Art + "/DaySky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (!sky)
            {
                sky = new Material(Shader.Find("Skybox/Procedural"));
                sky.SetColor("_GroundColor", new Color(.66f,.74f,.78f));
                sky.SetFloat("_AtmosphereThickness", .91f);
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            RenderSettings.skybox = sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.77f, .84f, .89f);
            RenderSettings.fogStartDistance = 14f;
            RenderSettings.fogEndDistance = 88f;
            Box(root, "Courtyard", "Skyline", -64000, -19200, -64000, 144000, 200, 144000, false);
            var random = new System.Random(74);
            foreach (int direction in new[] { -1, 1 })
            {
                for (int index = -4; index <= 4; index++)
                {
                    int west = index * 13200 + random.Next(2500);
                    int south = 5000 + direction * random.Next(29000, 56000) - 3400;
                    int height = random.Next(5, 14) * 3000;
                    Box(root, "Neighbour", "Skyline", west, -19000, south, 10300, height, 6800, false);
                    Box(root, "Roof", "Skyline", west + 2100, height - 19000, south + 2100, 4300, 2100, 2200, false);
                }
            }
        }
    }
}
