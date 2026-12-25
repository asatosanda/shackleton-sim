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
        public SpeedCheck Speed;

        float smoothedFrame = 1 / 60f;
        bool announced, hidden;
        GUIStyle style, centered;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.U))
                hidden = !hidden;
            smoothedFrame = Mathf.Lerp(smoothedFrame, Time.unscaledDeltaTime, 0.05f);
            if (Terrain.Ready && Sunlight.Ready && Session.Running && !announced)
            {
                announced = true;
                Debug.Log($"Shackleton ready: {Terrain.PatchCount} patches");
            }
        }

        void OnGUI()
        {
            if (hidden)
                return;
            float scale = Mathf.Max(1, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = false };
            centered ??= new GUIStyle(style) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(16, 12, 1100, 220), Status(), style);
            if (announced && Session.State.Mission == MissionResult.Underway)
            {
                Mark("Dig site", Mission.SiteX, Mission.SiteY, scale);
                Mark("Base", Mission.BaseX, Mission.BaseY, scale);
            }
        }

        static string Trouble(RoverState s) =>
            s.Slip > 0.8 && System.Math.Abs(s.RimSpeed) > 0.1 ? ". Wheels are spinning: turn downhill or empty the bucket"
            : s.DigForce > 0 ? $". Blade force {s.DigForce:0} N" : "";

        string Sun(RoverState s)
        {
            double degrees = Sunlight.State.Elevation(s.X, s.Y) * 180 / System.Math.PI;
            return $"Sun {System.Math.Abs(degrees):0.0}° {(degrees < 0 ? "below" : "above")} level, {100 * s.Sunlit:0}% visible";
        }

        static string Battery(RoverState s)
        {
            if (s.BatteryEmpty)
                return "Battery empty. Press M to start the mission again.";
            double net = s.Solar - s.Load;
            string left = net < 0 ? $", {-s.Charge / net:0.0} h left at this rate" : "";
            return $"Battery {100 * s.Charge / Power.Capacity:0.0}%, solar {s.Solar:0} W, using {s.Load:0} W{left}{(s.Asleep ? ". Asleep: 25 minutes pass each second" : "")}";
        }

        static string Goal(RoverState s)
        {
            double needed = Mission.Needed * 1000, sample = Telemetry.Liters(s.Sample), delivered = Telemetry.Liters(s.Delivered);
            switch (s.Mission)
            {
                case MissionResult.None: return "Press M for the mission. It starts on the date shown.";
                case MissionResult.Passed: return $"Mission passed: {delivered:0} L delivered with {s.Charge:0} Wh left.";
                case MissionResult.BatteryEmpty: return "Mission failed: the battery ran out.";
                case MissionResult.TooLate: return "Mission failed: time ran out.";
            }
            bool wrongSoil = s.Bucket >= Simulation.BucketSize * 0.95 && delivered + sample < needed;
            string next = wrongSoil ? "The bucket is full of soil from elsewhere: hold H to dump it"
                : delivered + sample >= needed
                ? Mission.AtBase(s) ? "You are at the base: hold H to dump" : "Bring the soil back to the base"
                : Mission.AtSite(s) ? "You are at the dig site: hold G and drive slowly" : "Drive to the dig site, where the Sun never shines";
            return $"Mission: {next}. {sample:0} L of site soil aboard, {delivered:0} of {needed:0} L delivered, {(s.Deadline - s.Time) / 3600000.0:0.0} h left.";
        }

        /// <summary>Names a place over the terrain, or at the edge of the screen when it is out of view.</summary>
        void Mark(string name, double x, double y, float scale)
        {
            if (!Terrain.Store.TryAnyHeight(x, y, out double height))
                return;
            RoverState s = Session.State;
            double distance = System.Math.Sqrt((x - s.X) * (x - s.X) + (y - s.Y) * (y - s.Y));
            if (distance < 5)
                return;
            Vector3 at = Terrain.Camera.WorldToViewportPoint(Terrain.ScenePoint(x, y, height + 3));
            float across = at.z > 0 ? at.x : at.x < 0.5f ? 1 : 0, down = at.z > 0 ? 1 - at.y : 0.5f;
            float width = Screen.width / scale, tall = Screen.height / scale;
            string arrow = across < 0.02f ? "< " : "", after = across > 0.98f ? " >" : "";
            var box = new Rect(Mathf.Clamp(across * width - 90, 8, width - 188), Mathf.Clamp(down * tall - 24, 200, tall - 32), 180, 24);
            GUI.Label(box, $"{arrow}{name}, {distance:0} m{after}", centered);
        }

        string Status()
        {
            if (Terrain.Error != null)
                return Terrain.Error;
            if (Speed.Report != null)
                return Speed.Report;
            if (!announced)
                return Terrain.Ready ? "Working out the shadows" : $"Loading NASA terrain: {Terrain.Remaining} pieces left";
            RoverState s = Session.State;
            string controls = Rig.Flying
                ? "W A S D to fly, Q and E for down and up, Shift for fast. Tab returns to the rover."
                : "W A S D to drive. Hold G to dig, H to dump, Z to sleep and charge. Scroll to zoom. Tab to fly.";
            string slope = $"{Mathf.Atan((float)s.Pitch) * Mathf.Rad2Deg:0}° pitch, {Mathf.Atan((float)s.Roll) * Mathf.Rad2Deg:0}° roll";
            string date = Session.Recording || Session.Replaying ? "" : " Hold , or . to change the date (Shift for fast).";
            return $"{controls} Drag to look.\n"
                 + $"T for speed (now {Session.Rate}x). R to {(Session.Recording ? "stop recording" : "record")}, P to replay, C to save telemetry. F for {(Sunlight.HelperLight ? "true light only" : "a helper light")}. [ and ] for exposure. U to hide this.\n"
                 + $"{Goal(s)}\n"
                 + $"{Battery(s)}\n"
                 + $"{SunTable.ToDate(s.Time):yyyy-MM-dd HH:mm} UTC, {Sun(s)}.{date}\n"
                 + $"{s.Speed:0.0} m/s, {slope}, {s.Distance:0} m driven, elevation {s.Height:0.0} m, {1 / smoothedFrame:0} fps\n"
                 + $"Slip {100 * s.Slip:0}%, sinkage {100 * s.Sinkage:0.0} cm, wheels {s.Power:0} W, bucket {Telemetry.Liters(s.Bucket):0} of {1000 * RoverSpec.Bucket:0} L{Trouble(s)}\n"
                 + $"{Session.Message}\nTerrain: NASA LOLA. Craters under 16 m are synthesized.";
        }
    }
}
