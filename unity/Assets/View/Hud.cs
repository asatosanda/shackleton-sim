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
        public Sunlight Sunlight;

        float smoothedFrame = 1 / 60f;
        bool announced;
        GUIStyle style;

        void Update()
        {
            smoothedFrame = Mathf.Lerp(smoothedFrame, Time.unscaledDeltaTime, 0.05f);
            if (Terrain.Ready && Sunlight.Ready && Session.Running && !announced)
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
            GUI.Label(new Rect(16, 12, 1100, 200), Status(), style);
        }

        string Sun(RoverState s)
        {
            double degrees = Sunlight.State.Elevation(s.X, s.Y) * 180 / System.Math.PI;
            return $"Sun {System.Math.Abs(degrees):0.0}° {(degrees < 0 ? "below" : "above")} level, {100 * Sunlight.VisibleAt(s.X, s.Y):0}% visible";
        }

        string Status()
        {
            if (Terrain.Error != null)
                return Terrain.Error;
            if (!announced)
                return Terrain.Ready ? "Working out the shadows" : $"Loading NASA terrain: {Terrain.Remaining} pieces left";
            RoverState s = Session.State;
            string controls = Rig.Flying
                ? "W A S D to fly, Q and E for down and up, Shift for fast. Tab returns to the rover."
                : "W A S D to drive, scroll to zoom. Tab to fly.";
            string slope = $"{Mathf.Atan((float)s.Pitch) * Mathf.Rad2Deg:0}° pitch, {Mathf.Atan((float)s.Roll) * Mathf.Rad2Deg:0}° roll";
            return "Shackleton crater rim, from NASA LOLA elevation data. Craters under 16 m are synthesized.\n"
                 + "The driving is a placeholder.\n"
                 + $"{controls} Drag to look. R to {(Session.Recording ? "stop recording" : "record")}, P to replay.\n"
                 + $"Elevation {s.Height:0.0} m, {s.Speed:0.0} m/s, {slope}, {s.Distance:0} m driven, {1 / smoothedFrame:0} fps\n"
                 + $"{Sunlight.Time:yyyy-MM-dd HH:mm} UTC, {Sun(s)}. Hold , or . to move time (Shift for fast).\n"
                 + $"Exposure {Sunlight.Exposure:0.0} stops, change with [ and ]. F for {(Sunlight.HelperLight ? "true light only" : "a helper light")}.\n"
                 + Session.Message;
        }
    }
}
