namespace Shackleton.Core
{
    public enum MissionResult { None, Underway, Passed, BatteryEmpty, TooLate }

    /// <summary>
    /// Bring soil from a crater that the Sun never reaches back to the base on the sunlit rim, before
    /// the battery or the time runs out. See docs/design/mission.md.
    /// </summary>
    public static class Mission
    {
        public const double BaseX = -2687.5, BaseY = -6092.5, BaseRadius = 10;
        public const double SiteX = -2542.5, SiteY = -5087.5, SiteRadius = 12;
        /// <summary>Soil to deliver, in cubic meters.</summary>
        public const double Needed = 0.05;
        public const double Hours = 24;
        /// <summary>Battery at the start, as a share of full.</summary>
        public const double StartCharge = 0.1;

        public static RoverState Start(long time, double charge = StartCharge) => new RoverState
        {
            X = BaseX, Y = BaseY, HeadingX = 1, Time = time, Charge = charge * Power.Capacity,
            Mission = MissionResult.Underway, Deadline = time + (long)(Hours * 3600000)
        };

        public static bool AtBase(RoverState s) => Within(s, BaseX, BaseY, BaseRadius);
        public static bool AtSite(RoverState s) => Within(s, SiteX, SiteY, SiteRadius);

        static bool Within(RoverState s, double x, double y, double radius) =>
            (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y) <= radius * radius;

        /// <summary>Decides the result. Once decided, it stays.</summary>
        public static void Judge(ref RoverState s)
        {
            if (s.Mission != MissionResult.Underway)
                return;
            if (s.Delivered * SoilLayer.VolumeStep >= Needed)
                s.Mission = MissionResult.Passed;
            else if (s.BatteryEmpty)
                s.Mission = MissionResult.BatteryEmpty;
            else if (s.Time >= s.Deadline)
                s.Mission = MissionResult.TooLate;
        }
    }
}
