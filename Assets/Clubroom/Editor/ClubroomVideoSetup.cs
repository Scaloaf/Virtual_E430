// Puts the VRChat SDK's sample sync video player (AVPro + URL input) on the Clubroom monitor.
//   Tools > Clubroom > Add Video Player (URL input)
// Uses: Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VideoPlayers/UdonSyncPlayer (AVPro).prefab
// - the sample's Screen takes the monitor panel mesh (AV_VideoScreen) and the M_VideoScreen material
// - the URL input panel goes to MARK_VideoUI (column face beside the window), the audio to the monitor
// AVPro does not play inside the Unity editor: test with VRChat (Build & Test).
#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clubroom.EditorTools
{
    public static class ClubroomVideoSetup
    {
        const string SamplePrefab = "Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VideoPlayers/UdonSyncPlayer (AVPro).prefab";
        const string PlayerName = "Clubroom_VideoPlayer";
        const float UiWidth = 0.50f;        // metres
        const float AudioRange = 10f;       // metres

        [MenuItem("Tools/Clubroom/Add Video Player (URL input)")]
        public static void AddVideoPlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SamplePrefab);
            if (prefab == null) { Debug.LogError($"[Clubroom] Sample prefab not found: {SamplePrefab}"); return; }

            var room = FindRoom();
            if (room == null) { Debug.LogError("[Clubroom] Put Clubroom.fbx in the scene first."); return; }
            var screenSrc = FindDeep(room.transform, "AV_VideoScreen");
            var ui = FindDeep(room.transform, "MARK_VideoUI");
            var uiFacing = FindDeep(room.transform, "MARK_VideoUI_Facing");
            if (screenSrc == null) { Debug.LogError("[Clubroom] AV_VideoScreen not found in Clubroom.fbx (re-import the latest FBX)."); return; }

            var old = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == PlayerName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene());
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Undo.RegisterCreatedObjectUndo(go, "Add Clubroom Video Player");
            go.name = PlayerName;
            var srcMR = screenSrc.GetComponent<MeshRenderer>();
            var srcMF = screenSrc.GetComponent<MeshFilter>();
            Vector3 center = srcMR.bounds.center;
            go.transform.SetPositionAndRotation(center, Quaternion.identity);
            go.transform.localScale = Vector3.one;

            // 1) screen: the sample Screen object takes over the monitor panel
            var screen = go.transform.Find("Screen");
            screen.SetPositionAndRotation(screenSrc.position, screenSrc.rotation);
            screen.localScale = screenSrc.lossyScale;
            screen.GetComponent<MeshFilter>().sharedMesh = srcMF.sharedMesh;
            var mat = srcMR.sharedMaterial;
            if (mat == null || mat.shader.name != "Clubroom/VideoScreen")
                Debug.LogWarning("[Clubroom] M_VideoScreen is not set up yet: run Tools > Clubroom > Setup Materials first.");
            var mr = screen.GetComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { mat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(screen.gameObject, 0);   // emissive video: keep out of the lightmap bake
            foreach (var c in screen.GetComponents<Collider>()) Object.DestroyImmediate(c);
            srcMR.enabled = false;                                            // the FBX copy stays as a hidden placeholder

            // 2) URL input panel on the column face beside the window
            var canvas = go.transform.Find("Canvas") as RectTransform;
            if (canvas != null && ui != null)
            {
                Vector3 look = uiFacing != null ? ui.position - uiFacing.position : Vector3.forward;
                look.y = 0f;
                canvas.SetPositionAndRotation(ui.position, Quaternion.LookRotation(look.normalized, Vector3.up));
                float w = Mathf.Max(1f, canvas.sizeDelta.x);
                canvas.localScale = Vector3.one * (UiWidth / w);
            }

            // 3) sound from the monitor / speakers
            var audio = go.transform.Find("Audio Source");
            if (audio != null)
            {
                audio.position = center;
                var src = audio.GetComponent<AudioSource>();
                if (src != null) { src.spatialBlend = 1f; src.minDistance = 1f; src.maxDistance = AudioRange; src.rolloffMode = AudioRolloffMode.Linear; }
                foreach (var c in audio.GetComponents<MonoBehaviour>().Where(c => c != null && c.GetType().Name.Contains("SpatialAudioSource")))
                {
                    var so = new SerializedObject(c);
                    var far = so.FindProperty("Far"); if (far != null) far.floatValue = AudioRange;
                    var gain = so.FindProperty("Gain"); if (gain != null) gain.floatValue = 6f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log("[Clubroom] Video player added. In VRChat, paste a video URL into the panel beside the window.");
        }

        static GameObject FindRoom()
        {
            foreach (var g in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(g);
                if (src != null && AssetDatabase.GetAssetPath(src).EndsWith("/Clubroom.fbx")) return g;
                if (FindDeep(g.transform, "AV_VideoScreen") != null) return g;
            }
            return null;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }
    }
}
#endif
