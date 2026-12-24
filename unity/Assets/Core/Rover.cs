using System;

namespace Shackleton.Core
{
    /// <summary>Rover dimensions in meters. docs/ROVER_SPEC.md describes them for modeling.</summary>
    public static class RoverSpec
    {
        public const double WheelRadius = 0.25, WheelWidth = 0.20, Wheelbase = 1.30, Track = 1.40;
        public const double BodyLength = 1.30, BodyWidth = 1.10, BodyHeight = 0.55, GroundClearance = 0.35;
        public const double MastHeight = 2.20;
    }

    /// <summary>One tick of driver input, in percent. Whole numbers keep recordings exact.</summary>
    public readonly struct RoverInput : IEquatable<RoverInput>
    {
        public readonly sbyte Throttle, Steer;

        public RoverInput(int throttle, int steer)
        {
            Throttle = (sbyte)Math.Max(-100, Math.Min(100, throttle));
            Steer = (sbyte)Math.Max(-100, Math.Min(100, steer));
        }

        public bool Equals(RoverInput other) => Throttle == other.Throttle && Steer == other.Steer;
    }

    public struct RoverState
    {
        public long Tick;
        public double X, Y;                 // Map position of the center.
        public double HeadingX, HeadingY;   // Unit direction of travel on the map.
        public double Speed, Distance;
        public double Height, Pitch, Roll;  // Mean wheel height, then rise per meter forward and to the right.

        /// <summary>A fingerprint of every bit of the state (FNV-1a).</summary>
        public ulong Hash()
        {
            ulong hash = 14695981039346656037UL;
            Mix(ref hash, Tick);
            foreach (double value in new[] { X, Y, HeadingX, HeadingY, Speed, Distance, Height, Pitch, Roll })
                Mix(ref hash, BitConverter.DoubleToInt64Bits(value));
            return hash;
        }

        static void Mix(ref ulong hash, long bits)
        {
            for (int i = 0; i < 8; i++)
                hash = unchecked((hash ^ (byte)(bits >> (8 * i))) * 1099511628211UL);
        }
    }

    /// <summary>
    /// The simulation. It advances in fixed ticks and uses only arithmetic and square roots, so the
    /// same inputs give the same bits everywhere. Driving is a stand-in until the wheel and soil
    /// model arrives: speed follows the throttle and there is no slip.
    /// </summary>
    public sealed class Simulation
    {
        public const double Dt = 0.02;
        public const double TopSpeed = 3, Acceleration = 1, SteepestGrade = 0.47, TightestTurn = 3;
        const double Margin = 5;

        readonly IGround ground;
        RoverState state;

        public RoverState State => state;
        public IGround Ground => ground;

        public Simulation(IGround ground, double x, double y, double headingX, double headingY)
        {
            this.ground = ground;
            double length = Math.Sqrt(headingX * headingX + headingY * headingY);
            state = new RoverState { X = x, Y = y, HeadingX = headingX / length, HeadingY = headingY / length };
            if (ground.StateAround(x, y, Margin) != GroundState.Ready)
                throw new InvalidOperationException("The ground at the start is not loaded.");
            Settle();
        }

        /// <summary>Whether the next tick has the ground it needs. If not, wait without ticking.</summary>
        public bool CanStep => ground.StateAround(state.X, state.Y, Margin) != GroundState.Loading;

        public void Step(RoverInput input)
        {
            double target = input.Throttle / 100.0 * TopSpeed;
            // Pitch is rise per meter forward, so climbing means it has the same sign as the motion.
            if (target * state.Pitch > 0 && Math.Abs(state.Pitch) > SteepestGrade)
                target = 0;
            double change = Acceleration * Dt;
            state.Speed += Math.Max(-change, Math.Min(change, target - state.Speed));

            // Turn by an exact rotation built from the half-angle, which needs no sine or cosine.
            double half = input.Steer / 100.0 * state.Speed / TightestTurn * Dt / 2;
            double scale = 1 / (1 + half * half);
            double cos = (1 - half * half) * scale, sin = 2 * half * scale;
            double hx = state.HeadingX * cos + state.HeadingY * sin;
            double hy = state.HeadingY * cos - state.HeadingX * sin;
            double length = Math.Sqrt(hx * hx + hy * hy);
            state.HeadingX = hx / length;
            state.HeadingY = hy / length;

            double step = state.Speed * Dt / Math.Sqrt(1 + state.Pitch * state.Pitch);
            double x = state.X + state.HeadingX * step, y = state.Y + state.HeadingY * step;
            if (ground.StateAround(x, y, Margin) == GroundState.Outside)
                state.Speed = 0;
            else
            {
                state.X = x;
                state.Y = y;
                state.Distance += Math.Abs(state.Speed) * Dt;
            }
            state.Tick++;
            Settle();
        }

        void Settle()
        {
            double fx = state.HeadingX * RoverSpec.Wheelbase / 2, fy = state.HeadingY * RoverSpec.Wheelbase / 2;
            double rx = state.HeadingY * RoverSpec.Track / 2, ry = -state.HeadingX * RoverSpec.Track / 2;
            double frontLeft = ground.Height(state.X + fx - rx, state.Y + fy - ry);
            double frontRight = ground.Height(state.X + fx + rx, state.Y + fy + ry);
            double backLeft = ground.Height(state.X - fx - rx, state.Y - fy - ry);
            double backRight = ground.Height(state.X - fx + rx, state.Y - fy + ry);
            state.Height = (frontLeft + frontRight + backLeft + backRight) / 4;
            state.Pitch = (frontLeft + frontRight - backLeft - backRight) / (2 * RoverSpec.Wheelbase);
            state.Roll = (frontRight + backRight - frontLeft - backLeft) / (2 * RoverSpec.Track);
        }
    }
}
