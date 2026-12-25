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
            GUI.Label(new Rect(16, 12, 1100, 220), Status(), style);
        }

        static double Liters(RoverState s) => s.Bucket * SoilLayer.VolumeStep * 1000;

        static string Trouble(RoverState s) =>
            s.Slip > 0.8 && System.Math.Abs(s.RimSpeed) > 0.1 ? ". Wheels are spinning: turn downhill or empty the bucket"
            : s.DigForce > 0 ? $". Blade force {s.DigForce:0} N" : "";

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
                : "W A S D to drive, hold G to dig and H to dump. Scroll to zoom. Tab to fly.";
            string slope = $"{Mathf.Atan((float)s.Pitch) * Mathf.Rad2Deg:0}° pitch, {Mathf.Atan((float)s.Roll) * Mathf.Rad2Deg:0}° roll";
            return "Shackleton crater rim, from NASA LOLA elevation data. Craters under 16 m are synthesized.\n"
                 + $"{controls} Drag to look. R to {(Session.Recording ? "stop recording" : "record")}, P to replay.\n"
                 + $"Elevation {s.Height:0.0} m, {s.Speed:0.0} m/s, {slope}, {s.Distance:0} m driven, {1 / smoothedFrame:0} fps\n"
                 + $"Slip {100 * s.Slip:0}%, sinkage {100 * s.Sinkage:0.0} cm, wheels {s.Power:0} W, bucket {Liters(s):0} of {1000 * RoverSpec.Bucket:0} L{Trouble(s)}\n"
                 + $"{Sunlight.Time:yyyy-MM-dd HH:mm} UTC, {Sun(s)}. Hold , or . to move time (Shift for fast).\n"
                 + $"Exposure {Sunlight.Exposure:0.0} stops, change with [ and ]. F for {(Sunlight.HelperLight ? "true light only" : "a helper light")}.\n"
                 + Session.Message;
        }
    }
}
