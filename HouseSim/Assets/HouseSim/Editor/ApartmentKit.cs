using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HouseSim.EditorTools
{
    public static class ApartmentKit
    {
        public const string Art = "Assets/HouseSim/Art/Apartment";
        private static readonly Dictionary<string, Material> finishes = new Dictionary<string, Material>();

        public static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        public static GameObject Box(Transform parent, string name, string finish, int westMm, int bottomMm,
            int southMm, int widthMm, int heightMm, int depthMm, bool solid = true)
        {
            if (widthMm <= 0 || heightMm <= 0 || depthMm <= 0)
                throw new ArgumentOutOfRangeException(name, "Invalid box dimensions");
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            var extent = new Vector3(widthMm, heightMm, depthMm);
            block.transform.localScale = extent / 1000f;
            block.transform.localPosition = (new Vector3(westMm, bottomMm, southMm) + extent * .5f) / 1000f;
            if (!solid)
                Object.DestroyImmediate(block.GetComponent<Collider>());
            var renderer = block.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = Finish(finish);
            if (finish == "Glass" || finish == "Frosted" || finish == "Skyline")
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            else
                SetStatic(renderer);
            return block;
        }

        public static void SetStatic(MeshRenderer renderer)
        {
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.ContributeGI);
            renderer.receiveGI = ReceiveGI.Lightmaps;
            if (renderer.bounds.size.sqrMagnitude < .025f)
                renderer.scaleInLightmap = .25f;
        }

        public static void PrepareMaterials()
        {
            finishes.Clear();
            if (!AssetDatabase.IsValidFolder(Art + "/Materials"))
                AssetDatabase.CreateFolder(Art, "Materials");
            foreach (var surface in new[] { "Concrete", "Screed", "Oak" })
            {
                foreach (var channel in new[] { "Base", "Normal", "Metal" })
                {
                    string path = $"{Art}/Textures/{surface}_{channel}.png";
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (!importer)
                        throw new InvalidOperationException($"Missing texture {path}");
                    var type = channel == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    bool color = channel == "Base";
                    if (importer.textureType == type && importer.sRGBTexture == color && importer.anisoLevel == 8)
                        continue;
                    importer.textureType = type;
                    importer.sRGBTexture = color;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.anisoLevel = 8;
                    importer.SaveAndReimport();
                }
            }
        }

        public static Material Finish(string key)
        {
            if (finishes.TryGetValue(key, out var known) && known)
                return known;
            string path = $"{Art}/Materials/{key}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing)
                return finishes[key] = existing;
            bool metric = key == "Concrete" || key == "Screed" || key == "Ceiling" || key == "Reveal";
            var shader = Shader.Find(key switch
            {
                "Skyline" => "HouseSim/Skyline",
                "Frosted" => "HouseSim/Frosted Daylight",
                _ => metric ? "HouseSim/Meter Surface" : "Universal Render Pipeline/Lit"
            });
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException($"Unsupported shader for {key}");
            var material = new Material(shader);
            void Tint(int rgb, float smoothness = .24f, float metallic = 0)
            {
                material.SetColor("_BaseColor", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
                material.SetFloat("_Smoothness", smoothness);
                if (!metric)
                    material.SetFloat("_Metallic", metallic);
            }
            void Maps(string surface, float repeat, float relief)
            {
                Texture2D Map(string channel) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{surface}_{channel}.png");
                material.SetTexture("_BaseMap", Map("Base"));
                material.SetTextureScale("_BaseMap", Vector2.one * repeat);
                material.SetTexture("_BumpMap", Map("Normal"));
                material.SetFloat("_BumpScale", relief);
                material.SetTexture("_MetallicGlossMap", Map("Metal"));
                if (!metric)
                {
                    material.EnableKeyword("_NORMALMAP");
                    material.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
            }
            switch (key)
            {
                case "Concrete": Tint(0xF5F5F1, .92f); Maps("Concrete", .5f, 1.05f); break;
                case "Ceiling": Tint(0xE6E7E7, .85f); Maps("Concrete", .55f, .82f); break;
                case "Screed": Tint(0xDEDEDC, .9f); Maps("Screed", .5f, 1.2f); break;
                case "Insulation": Tint(0xBFAE93, .94f); break;
                case "Reveal": Tint(0xDEDDDA, .75f); Maps("Concrete", .66f, .88f); break;
                case "Oak": Tint(0xFFFFFF, .93f); Maps("Oak", 1, .75f); break;
                case "Door": Tint(0x827972, .3f); break;
                case "Frame": Tint(0x374348, .46f, .34f); break;
                case "Gasket": Tint(0x182021); break;
                case "Joint": Tint(0x737777); break;
                case "Ceramic": Tint(0xF1EEE8, .72f); break;
                case "Steel": Tint(0xB3BFBD, .78f, .8f); break;
                case "Copper": Tint(0xB37D4C, .56f, .69f); break;
                case "Graphite": Tint(0x30383B, .34f); break;
                case "Sill": Tint(0xBCBDB8, .42f); break;
                case "Rail": Tint(0x4C565B, .45f, .4f); break;
                case "Pipe": Tint(0xD4D8D6); break;
                case "Cap": Tint(0xC4592E); break;
                case "Tile": Tint(0xD7D5C7, .34f); break;
                case "Glass":
                    Tint(0xAECBD3, .92f);
                    material.SetColor("_BaseColor", new Color(.75f,.86f,.9f,.085f));
                    material.SetFloat("_Surface", 1f);
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    material.SetFloat("_ZWrite", 0);
                    material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    material.SetOverrideTag("RenderType", "Transparent");
                    material.renderQueue = (int)RenderQueue.Transparent;
                    break;
                case "Frosted":
                    material.SetTexture("_Grain", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Textures/Screed_Base.png"));
                    break;
                case "Skyline": break;
                default: throw new ArgumentException($"Unknown material: {key}");
            }
            AssetDatabase.CreateAsset(material, path);
            return finishes[key] = material;
        }
    }
}
