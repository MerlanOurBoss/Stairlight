using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Stairlight
{
    /// <summary>
    /// The stairwell in the editor without pressing Play. The scene's GameDirector builds it into
    /// "[Preview] Stairwell", which is never saved and can't be edited, is rebuilt whenever the director's
    /// settings change and is removed before Play, where the game builds its own. Lamps are shown lit;
    /// the Game view looks from the player's spawn point.
    /// </summary>
    [InitializeOnLoad]
    static class StairwellPreview
    {
        const string RootName = "[Preview] Stairwell";
        const HideFlags Flags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild | HideFlags.NotEditable;
        const float EyeHeight = 1.6f; // PlayerController.EyeHeight

        /// <summary>The layout shown while GameDirector.Seed is 0 (in the game: a new layout every attempt).</summary>
        static int previewSeed = 1;
        static bool queued;

        static StairwellPreview()
        {
            GameDirector.Validated += Queue;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) Clear();
                else if (state == PlayModeStateChange.EnteredEditMode) Queue();
            };
            Queue(); // after a script reload
        }

        public static void Reroll()
        {
            previewSeed = Random.Range(1, int.MaxValue);
            Queue();
        }

        static void Queue()
        {
            if (queued || EditorApplication.isPlayingOrWillChangePlaymode) return;
            queued = true;
            // Next editor tick: OnValidate may not create objects, and a burst of changes builds once.
            // Not delayCall: it waits for a repaint, which an unfocused editor may never do.
            EditorApplication.update += Rebuild;
        }

        static void Rebuild()
        {
            EditorApplication.update -= Rebuild;
            queued = false;
            Clear();
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var director = Object.FindAnyObjectByType<GameDirector>();
            if (director == null || !director.enabled) return;

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, director.gameObject.scene);
            try
            {
                director.SetupRendering().transform.SetParent(root.transform, false);
                var stairwell = director.BuildStairwell(director.Seed != 0 ? director.Seed : previewSeed, root.transform);
                foreach (var lamp in stairwell.Lamps) lamp.ShowLit();

                var cam = new GameObject("Camera_PlayerSpawn").AddComponent<Camera>();
                cam.transform.SetParent(root.transform, false);
                cam.transform.SetPositionAndRotation(stairwell.SpawnPosition + Vector3.up * EyeHeight,
                                                     Quaternion.Euler(0f, stairwell.SpawnYaw, 0f));
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 60f;
                cam.fieldOfView = PlayerController.BaseFov;
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            finally
            {
                // Even half-built after an error, nothing of it may end up in the saved scene.
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = Flags;
            }
        }

        /// <summary>
        /// Every preview, also the ones a reopened or closed scene left behind: DontSave objects outlive their
        /// scene, and an orphan would stand inside the game's stairwell in Play.
        /// </summary>
        static void Clear()
        {
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.name == RootName && go.transform.parent == null && !EditorUtility.IsPersistent(go)) Destroy(go);
        }

        /// <summary>With the meshes, materials and volume profile built for it: in the editor nothing else frees them.</summary>
        static void Destroy(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) Free(m);
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) Free(f.sharedMesh);
            foreach (var v in root.GetComponentsInChildren<Volume>(true))
            {
                if (v.sharedProfile == null) continue;
                foreach (var c in v.sharedProfile.components) Free(c);
                Free(v.sharedProfile);
            }
            Object.DestroyImmediate(root);
        }

        static void Free(Object o)
        {
            if (o != null && !EditorUtility.IsPersistent(o)) Object.DestroyImmediate(o);
        }
    }

    [CustomEditor(typeof(GameDirector))]
    class GameDirectorEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (Application.isPlaying) return;
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(((GameDirector)target).Seed != 0))
                if (GUILayout.Button(new GUIContent("Превью: другая раскладка",
                        "Показать в редакторе другую случайную раскладку (при Seed = 0). В игре она и так новая на каждую попытку.")))
                    StairwellPreview.Reroll();
        }
    }
}
