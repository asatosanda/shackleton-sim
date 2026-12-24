using UnityEngine;

namespace Shackleton.View
{
    /// <summary>Mouse look and keyboard flight that stays above the ground.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FlyCamera : MonoBehaviour
    {
        const float MinimumClearance = 2, Speed = 60, FastSpeed = 600, LookDegreesPerPixel = 0.15f;

        public TerrainView Terrain;

        float yaw = 95, pitch = 12, smoothedFrame = 1 / 60f;
        bool placed;
        Vector3 lastMouse;
        GUIStyle style;

        void Update()
        {
            smoothedFrame = Mathf.Lerp(smoothedFrame, Time.unscaledDeltaTime, 0.05f);
            if (!Terrain.Ready)
                return;
            if (!placed && Terrain.TryGetGround(Vector3.zero, out float start, out _))
            {
                transform.position = new Vector3(0, start + 120, 0);
                placed = true;
                Debug.Log($"Shackleton ready: {Terrain.Total} tiles");
            }

            if (Input.GetMouseButtonDown(0))
                lastMouse = Input.mousePosition;
            if (Input.GetMouseButton(0))
            {
                Vector3 moved = Input.mousePosition - lastMouse;
                lastMouse = Input.mousePosition;
                yaw += moved.x * LookDegreesPerPixel;
                pitch = Mathf.Clamp(pitch - moved.y * LookDegreesPerPixel, -85, 85);
            }
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);

            var direction = new Vector3(Axis(KeyCode.D, KeyCode.A), Axis(KeyCode.E, KeyCode.Q), Axis(KeyCode.W, KeyCode.S));
            float speed = Input.GetKey(KeyCode.LeftShift) ? FastSpeed : Speed;
            Vector3 next = transform.position + transform.rotation * direction * (speed * Mathf.Min(Time.deltaTime, 0.1f));
            if (Terrain.TryGetGround(next, out float ground, out _))
            {
                next.y = Mathf.Max(next.y, ground + MinimumClearance);
                transform.position = next;
            }
        }

        static float Axis(KeyCode positive, KeyCode negative) =>
            (Input.GetKey(positive) ? 1 : 0) - (Input.GetKey(negative) ? 1 : 0);

        void OnGUI()
        {
            float scale = Mathf.Max(1, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = false };
            GUI.Label(new Rect(16, 12, 900, 120), Status(), style);
        }

        string Status()
        {
            if (Terrain.Error != null)
                return Terrain.Error;
            if (!placed)
                return $"Loading NASA terrain: {Terrain.Loaded} of {Terrain.Total} tiles";
            Terrain.TryGetGround(transform.position, out float ground, out double elevation);
            return "Shackleton crater rim, from NASA LOLA elevation data. The sun is a placeholder.\n"
                 + "Drag to look. W A S D to move, Q and E for down and up, Shift for fast.\n"
                 + $"Ground elevation {elevation:0} m, camera {transform.position.y - ground:0} m above it, {1 / smoothedFrame:0} fps";
        }
    }
}
