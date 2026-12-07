using UnityEngine;

namespace Stairlight
{
    /// <summary>
    /// PS1-style output: the camera renders into a small 16:9 target with point filtering, which is
    /// drawn letterboxed (black bars on 16:10, 4:3 and ultrawide) over an otherwise black screen.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class PixelScreen : MonoBehaviour
    {
        public const float Aspect = 16f / 9f;

        /// <summary>Vertical resolution of the picture for cameras created from now on.</summary>
        public static int TargetHeight = 360;

        /// <summary>Where the picture is on screen, in GUI coordinates (top-left origin).</summary>
        public static Rect ScreenRect { get; private set; }

        RenderTexture target;

        void Awake()
        {
            var cam = GetComponent<Camera>();
            target = new RenderTexture(Mathf.RoundToInt(TargetHeight * Aspect), TargetHeight, 24, RenderTextureFormat.ARGB32)
            {
                name = "PixelScreen",
                filterMode = FilterMode.Point,
                antiAliasing = 1,
            };
            cam.targetTexture = target;

            // Nothing else renders to the screen: one empty camera keeps it black around the picture.
            var clear = new GameObject("ScreenClear").AddComponent<Camera>();
            clear.transform.SetParent(transform, false);
            clear.cullingMask = 0;
            clear.clearFlags = CameraClearFlags.SolidColor;
            clear.backgroundColor = Color.black;
            clear.depth = cam.depth - 1f;
            UpdateRect();
        }

        void OnDestroy()
        {
            if (target != null) target.Release();
        }

        static void UpdateRect()
        {
            float w = Screen.width, h = Screen.height;
            ScreenRect = w / h > Aspect
                ? new Rect((w - h * Aspect) * 0.5f, 0f, h * Aspect, h)
                : new Rect(0f, (h - w / Aspect) * 0.5f, w, w / Aspect);
        }

        void OnGUI()
        {
            GUI.depth = 10; // behind the director's overlays
            UpdateRect();
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(ScreenRect, target, ScaleMode.StretchToFill, false);
        }
    }
}
