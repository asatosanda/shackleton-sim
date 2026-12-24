using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>The text in the corner: controls, position and status.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public TerrainView Terrain;
        public Session Session;
        public CameraRig Rig;

        float smoothedFrame = 1 / 60f;
        bool announced;
        GUIStyle style;

        void Update()
        {
            smoothedFrame = Mathf.Lerp(smoothedFrame, Time.unscaledDeltaTime, 0.05f);
            if (Terrain.Ready && Session.Running && !announced)
            {
                announced = true;
                Debug.Log($"Shackleton ready: {Terrain.PatchCount} patches");
            }
        }

        void OnGUI()
        {
            float scale = Mathf.Max(1, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = false };
            GUI.Label(new Rect(16, 12, 1000, 160), Status(), style);
        }

        string Status()
        {
            if (Terrain.Error != null)
                return Terrain.Error;
            if (!announced)
                return $"Loading NASA terrain: {Terrain.Remaining} pieces left";
            RoverState s = Session.State;
            string controls = Rig.Flying
                ? "W A S D to fly, Q and E for down and up, Shift for fast. Tab returns to the rover."
                : "W A S D to drive, scroll to zoom. Tab to fly.";
            string slope = $"{Mathf.Atan((float)s.Pitch) * Mathf.Rad2Deg:0}° pitch, {Mathf.Atan((float)s.Roll) * Mathf.Rad2Deg:0}° roll";
            return "Shackleton crater rim, from NASA LOLA elevation data. Craters under 16 m are synthesized.\n"
                 + "The sun and the driving are placeholders.\n"
                 + $"{controls} Drag to look. R to {(Session.Recording ? "stop recording" : "record")}, P to replay.\n"
                 + $"Elevation {s.Height:0.0} m, {s.Speed:0.0} m/s, {slope}, {s.Distance:0} m driven, {1 / smoothedFrame:0} fps\n"
                 + Session.Message;
        }
    }
}
