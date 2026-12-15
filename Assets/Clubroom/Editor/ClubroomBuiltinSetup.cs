// Clubroom import helper for VRChat worlds: Unity 2022.3.22f1, Built-in Render Pipeline (Standard shader).
// Put Clubroom.fbx, Textures/, Editor/ under Assets/ (e.g. Assets/Clubroom/), then run
//   Tools > Clubroom > Setup Materials (Built-in / VRChat)
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Clubroom.EditorTools
{
    public static class ClubroomBuiltinSetup
    {
        const string FbxFileName = "Clubroom.fbx";
        const string QuestShader = "VRChat/Mobile/Standard Lite";   // same texture slots as Standard, no alpha
        // Quest download limit is 100 MB: 1K by default, 2K only where text must stay readable.
        static int AndroidMaxSize(string texName) => texName.StartsWith("T_PROPS_C_BaseColor") ? 2048 : 1024;

        struct Flat
        {
            public Color color; public float metallic; public float smoothness;
            public Color emission; public bool transparent;
            public Flat(Color c, float m, float s) { color = c; metallic = m; smoothness = s; emission = Color.black; transparent = false; }
        }

        static readonly Dictionary<string, Flat> FlatMaterials = new Dictionary<string, Flat>
        {
            { "M_Stainless_Satin", new Flat(new Color(0.81f, 0.81f, 0.80f), 1.0f, 0.68f) },
            { "M_SilverPaint",     new Flat(new Color(0.77f, 0.78f, 0.79f), 0.6f, 0.62f) },
            { "M_Alu_Anodized",    new Flat(new Color(0.85f, 0.86f, 0.87f), 1.0f, 0.70f) },
            { "M_Rubber_Black",    new Flat(new Color(0.15f, 0.15f, 0.15f), 0.0f, 0.40f) },
            { "M_Baseboard_Vinyl", new Flat(new Color(0.17f, 0.17f, 0.18f), 0.0f, 0.50f) },
            { "BO_RackWhite",      new Flat(new Color(0.74f, 0.75f, 0.74f), 0.0f, 0.65f) },
            { "BO_LightEmit",      new Flat(Color.white, 0.0f, 0.70f) { emission = new Color(0.93f, 0.97f, 1.0f) * 4.0f } },
            { "M_LED_Housing",     new Flat(new Color(0.91f, 0.91f, 0.91f), 0.0f, 0.58f) },
            { "M_LED_Diffuser",    new Flat(new Color(0.97f, 0.98f, 1.0f), 0.0f, 0.50f) { emission = new Color(0.93f, 0.97f, 1.0f) * 4.0f } },
            { "M_Glass_Wired",     new Flat(new Color(0.90f, 0.93f, 0.92f, 0.18f), 0.0f, 0.95f) { transparent = true } },
        };

        [MenuItem("Tools/Clubroom/Setup Materials (Built-in - VRChat)")]
        public static void Setup()
        {
            string fbxPath = FindFbx();
            if (fbxPath == null) { Debug.LogError($"[Clubroom] {FbxFileName} not found under Assets/."); return; }
            string root = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            string texDir = root + "/Textures";
            string matDir = root + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(root, "Materials");

            var std = Shader.Find("Standard");
            if (std == null) { Debug.LogError("[Clubroom] Standard shader not found."); return; }
            bool android = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;

            ConfigureTextures(texDir);

            var importer = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.Import;
            importer.generateSecondaryUV = true;   // lightmap UVs (UV1); UV0 = baked texture UVs
            importer.SaveAndReimport();

            var names = new HashSet<string>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (o is Material m) names.Add(m.name);

            int made = 0;
            foreach (var name in names)
            {
                string matPath = $"{matDir}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(std) { name = name }; AssetDatabase.CreateAsset(mat, matPath); }
                ApplyMaterial(mat, name, texDir, android);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
                made++;
            }
            AssetDatabase.SaveAssets();
            importer.SaveAndReimport();
            Debug.Log($"[Clubroom] Setup done: {made} materials. Place the model in the world scene and bake lighting.");
        }

        // Re-applies shaders for the active build target (called automatically when the platform is switched).
        public static void ApplyPlatformShaders()
        {
            string fbxPath = FindFbx();
            if (fbxPath == null) return;
            string root = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            string matDir = root + "/Materials";
            if (!AssetDatabase.IsValidFolder(matDir)) return;
            bool android = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { matDir }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null) continue;
                ApplyMaterial(mat, mat.name, root + "/Textures", android); n++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Clubroom] {n} materials set for {(android ? "Android (" + QuestShader + ")" : "PC (Standard)")}.");
        }

        [MenuItem("Tools/Clubroom/Re-apply Shaders for Current Platform")]
        static void ApplyMenu() => ApplyPlatformShaders();

        static void ApplyMaterial(Material mat, string name, string texDir, bool android)
        {
            if (name == "M_VideoScreen")         // video panel (see ClubroomVideoSetup): same shader on PC and Quest
            {
                var vs = Shader.Find("Clubroom/VideoScreen");
                if (vs != null) mat.shader = vs; else Debug.LogWarning("[Clubroom] Shaders/ClubroomVideoScreen.shader is missing.");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                return;
            }
            bool transparent = FlatMaterials.TryGetValue(name, out var f0) && f0.transparent;
            Shader sh = Shader.Find("Standard");
            if (android && !transparent)          // glass keeps Standard (transparent); everything else -> Standard Lite
            {
                var q = Shader.Find(QuestShader);
                if (q != null) sh = q; else Debug.LogWarning($"[Clubroom] '{QuestShader}' not found (VRChat SDK missing?) - using Standard.");
            }
            mat.shader = sh;
            if (name.StartsWith("MI_")) SetupBaked(mat, texDir, name.Substring(3));
            else if (FlatMaterials.TryGetValue(name, out var f)) SetupFlat(mat, f);
            else Debug.LogWarning($"[Clubroom] No rule for material '{name}', left as default.");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        internal static string FindFbx()
        {
            foreach (var guid in AssetDatabase.FindAssets("Clubroom t:Model"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.EndsWith("/" + FbxFileName)) return p;
            }
            return null;
        }

        static void ConfigureTextures(string texDir)
        {
            if (!AssetDatabase.IsValidFolder(texDir)) { Debug.LogWarning($"[Clubroom] Texture folder missing: {texDir}"); return; }
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { texDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                string f = Path.GetFileNameWithoutExtension(p);
                if (f.EndsWith("_Normal")) ti.textureType = TextureImporterType.NormalMap;
                else if (f.EndsWith("_MetallicSmoothness") || f.EndsWith("_AO")) { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = false; }
                else { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; }
                ti.maxTextureSize = 4096;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.crunchedCompression = true; ti.compressionQuality = 75;   // keeps world download size down
                // Quest (Android): 1K max (2K for the text atlas), ASTC.
                var android = ti.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = AndroidMaxSize(f);
                android.format = f.EndsWith("_Normal") ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
                android.compressionQuality = 50;
                ti.SetPlatformTextureSettings(android);
                ti.SaveAndReimport();
            }
        }

        static Texture2D Tex(string dir, string file) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{file}");

        static void SetupBaked(Material m, string texDir, string key)
        {
            m.SetColor("_Color", Color.white);
            var bc = Tex(texDir, $"T_{key}_BaseColor.png");
            if (bc) m.SetTexture("_MainTex", bc);
            var n = Tex(texDir, $"T_{key}_Normal.png");
            if (n) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            var ms = Tex(texDir, $"T_{key}_MetallicSmoothness.png");   // R = metallic, A = smoothness (Standard layout)
            if (ms)
            {
                m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICGLOSSMAP");
                m.SetFloat("_GlossMapScale", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            var ao = Tex(texDir, $"T_{key}_AO.png");
            if (ao) { m.SetTexture("_OcclusionMap", ao); m.SetFloat("_OcclusionStrength", 1f); }
            var em = Tex(texDir, $"T_{key}_Emission.png");          // e.g. fluorescent tube
            if (em)
            {
                m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", Color.white * 2.5f); m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
        }

        static void SetupFlat(Material m, Flat f)
        {
            m.SetColor("_Color", f.color);
            m.SetFloat("_Metallic", f.metallic);
            m.SetFloat("_Glossiness", f.smoothness);
            if (f.emission.maxColorComponent > 0f)
            {
                m.SetColor("_EmissionColor", f.emission); m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if (f.transparent)   // Standard "Transparent" mode
            {
                m.SetFloat("_Mode", 3f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
        }
    }

    // Switching the build target (PC <-> Android) swaps Standard <-> Standard Lite automatically.
    public class ClubroomPlatformSwitch : IActiveBuildTargetChanged
    {
        public int callbackOrder => 0;
        public void OnActiveBuildTargetChanged(BuildTarget previousTarget, BuildTarget newTarget) => ClubroomBuiltinSetup.ApplyPlatformShaders();
    }

    // Marks the room static and turns LIGHT_* markers into baked area lights on every (re)import.
    public class ClubroomModelPostprocessor : AssetPostprocessor
    {
        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.EndsWith("/Clubroom.fbx")) return;

            Bounds room = default; bool has = false; Renderer led = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!has) { room = r.bounds; has = true; } else room.Encapsulate(r.bounds);
                if (r.name.StartsWith("FIX_Fluor") || r.name.StartsWith("FIX_Light")) led = r;   // ceiling fluorescent fixture
            }

            var flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
                        StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "LIGHT_LineLED")
                {
                    var l = t.gameObject.AddComponent<Light>();
                    l.type = LightType.Area;                       // Unity 2022.3: Area (= rectangle), baked only
                    l.lightmapBakeType = LightmapBakeType.Baked;
                    l.color = new Color(0.93f, 0.97f, 1.0f);
                    l.intensity = 6f;
                    Vector3 longAxis = Vector3.right;
                    if (led != null)
                    {
                        var s = led.bounds.size;
                        longAxis = s.x >= s.z ? Vector3.right : Vector3.forward;
                        t.position = led.bounds.center - new Vector3(0f, led.bounds.extents.y + 0.005f, 0f);
                    }
                    t.rotation = Quaternion.LookRotation(Vector3.down, longAxis);
                    l.areaSize = new Vector2(0.10f, 1.20f);
                }
                else if (t.name == "LIGHT_Window")
                {
                    var l = t.gameObject.AddComponent<Light>();
                    l.type = LightType.Area;
                    l.lightmapBakeType = LightmapBakeType.Baked;
                    l.color = new Color(0.92f, 0.96f, 1.0f);
                    l.intensity = 3f;
                    Vector3 dir = room.center - t.position; dir.y = 0f;
                    if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
                    t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    l.areaSize = new Vector2(1.5f, 1.2f);
                }
            }
        }
    }
}
#endif
