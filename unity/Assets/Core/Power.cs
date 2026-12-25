using System;

namespace Shackleton.Core
{
    /// <summary>
    /// Solar panels, battery and loads, with the figures NASA gives for VIPER. See docs/design/power.md.
    /// </summary>
    public static class Power
    {
        /// <summary>Battery size in watt-hours.</summary>
        public const double Capacity = 5420;
        /// <summary>One panel facing the Sun squarely, in watts. The left, right and back sides each have one.</summary>
        public const double Panel = 320;
        /// <summary>Middle of the panels above the ground, in meters.</summary>
        public const double PanelHeight = RoverSpec.GroundClearance + RoverSpec.BodyHeight / 2;

        /// <summary>Asleep, a full battery lasts 50 hours.</summary>
        public const double AsleepLoad = Capacity / 50;
        /// <summary>For the blade and bucket. The middle of the range for VIPER's drill.</summary>
        public const double ToolLoad = 100;
        /// <summary>Computers, radio, lights and heaters. Working with the drill, a full battery lasts 9 hours.</summary>
        public const double AwakeLoad = Capacity / 9 - ToolLoad;
        /// <summary>Share of battery power that reaches the wheels. An assumption.</summary>
        public const double DriveEfficiency = 0.7;

        const double MeanSunRadius = 0.00465247;   // Radians, at the Earth's mean distance.

        public static double Solar(SunState sun, RoverState s)
        {
            if (s.Sunlit <= 0)
                return 0;
            sun.OnMap(s.X, s.Y, out double x, out double y, out double up);
            double length = Math.Sqrt(1 + up * up);
            double forward = (x * s.HeadingX + y * s.HeadingY + up * s.Pitch) / (length * Math.Sqrt(1 + s.Pitch * s.Pitch));
            double right = (x * s.HeadingY - y * s.HeadingX + up * s.Roll) / (length * Math.Sqrt(1 + s.Roll * s.Roll));
            double nearer = sun.Radius / MeanSunRadius;
            // One of the two sides always faces the Sun, and the back does when driving away from it.
            return Panel * s.Sunlit * nearer * nearer * (Math.Abs(right) + Math.Max(0, -forward));
        }

        public static double Load(RoverState s, Tool tool)
        {
            if (s.Asleep)
                return AsleepLoad;
            // Rolling downhill does not charge the battery.
            return AwakeLoad + Math.Max(0, s.Power) / DriveEfficiency + (tool == Tool.Dig || tool == Tool.Dump ? ToolLoad : 0);
        }
    }
}
