using System;

namespace Shackleton.Core
{
    /// <summary>Rover dimensions in meters. docs/ROVER_SPEC.md describes them for modeling.</summary>
    public static class RoverSpec
    {
        public const double WheelRadius = 0.25, WheelWidth = 0.20, Wheelbase = 1.30, Track = 1.40;
        public const double BodyLength = 1.30, BodyWidth = 1.10, BodyHeight = 0.55, GroundClearance = 0.35;
        public const double MastHeight = 2.20;

        /// <summary>Close to NASA's VIPER, in kilograms and meters.</summary>
        public const double Mass = 450, CenterOfMass = 0.60;
        public const double LugHeight = 0.01;

        /// <summary>The digging blade sits ahead of the front wheels, between their tracks.</summary>
        public const double BladeWidth = 0.80, BladeForward = 0.95, BladeRake = Math.PI / 4;
        public const double BladeRaised = -0.20, DeepestCut = 0.08;
        /// <summary>Bucket size in cubic meters.</summary>
        public const double Bucket = 0.10;
    }

    /// <summary>What the rover does besides driving. Asleep, it stops and the clock runs fast.</summary>
    public enum Tool { None, Dig, Dump, Sleep }

    /// <summary>One tick of driver input. Whole percentages keep recordings exact.</summary>
    public readonly struct RoverInput : IEquatable<RoverInput>
    {
        public readonly sbyte Throttle, Steer;
        public readonly Tool Tool;

        public RoverInput(int throttle, int steer, Tool tool = Tool.None)
        {
            Throttle = (sbyte)Math.Max(-100, Math.Min(100, throttle));
            Steer = (sbyte)Math.Max(-100, Math.Min(100, steer));
            Tool = tool;
        }

        public bool Equals(RoverInput other) => Throttle == other.Throttle && Steer == other.Steer && Tool == other.Tool;
    }

    public struct RoverState
    {
        public long Tick;
        public double X, Y;                 // Map position of the center.
        public double HeadingX, HeadingY;   // Unit direction of travel on the map.
        public double Speed, Drift;         // Over the ground: forward, and sideways to the right.
        public double RimSpeed, Distance;
        public double Height, Pitch, Roll;  // Mean wheel height, then rise per meter forward and to the right.
        public double Slip, Sinkage;        // Sinkage is the mean of the four wheels, in meters.
        public double Power;                // At the wheels, in watts.
        public double BladeDepth;           // Below the wheels' contact plane. Negative is raised.
        public double DigForce;
        public long Bucket;                 // Soil carried, in SoilLayer volume steps.
        public long Ground;                 // Fingerprint of every change to the soil.

        public long Time;                   // Milliseconds since 1970, UTC.
        public double Charge;               // Battery, in watt-hours.
        public double Solar, Load;          // Power coming in and going out, in watts.
        public double Sunlit;               // Visible share of the Sun at the panels.
        public bool Asleep;

        public MissionResult Mission;
        public long Deadline;               // Like Time.
        public long Sample;                 // Soil in the bucket that came from the dig site.
        public long Delivered;

        public bool BatteryEmpty => Charge <= 0;

        /// <summary>A fingerprint of every bit of the state (FNV-1a).</summary>
        public ulong Hash()
        {
            ulong hash = 14695981039346656037UL;
            Mix(ref hash, Tick);
            Mix(ref hash, Bucket);
            Mix(ref hash, Ground);
            foreach (long value in new[] { Time, Asleep ? 1 : 0, (long)Mission, Deadline, Sample, Delivered })
                Mix(ref hash, value);
            foreach (double value in new[] { Charge, Solar, Load, Sunlit, X, Y, HeadingX, HeadingY, Speed, Drift, RimSpeed, Distance, Height, Pitch, Roll,
                                             Slip, Sinkage, Power, BladeDepth, DigForce })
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
    /// same inputs give the same bits everywhere. See docs/design/wheel-and-soil.md.
    /// </summary>
    public sealed class Simulation
    {
        public const double Dt = 0.02, Gravity = 1.62;
        public const double TopSpeed = 1, Acceleration = 0.5, TightestTurn = 3;
        public const double SoilDensity = 1680;
        const double Margin = 16;             // Ground needed around the rover, for loose soil to slide on.
        const double Creep = 0.02;            // Below this speed, slip is measured against it instead.
        const double HoldingGrade = 0.6;      // Stopped wheels hold on slopes up to this, just under the soil's friction.
        const double BladeSpeed = 0.1, DumpRate = 0.05;   // m/s and m3/s.
        const double Raised = 0.02;           // Depths above this count as clear of the soil.

        static readonly Wheel Wheel = new Wheel(RoverSpec.WheelRadius, RoverSpec.WheelWidth, RoverSpec.LugHeight, Core.Soil.Lunar);
        // Soil and tool values from Wilkinson and DeGennaro (2007).
        static readonly Blade Blade = new Blade(RoverSpec.BladeWidth, Gravity, SoilDensity, 170, 1930,
                                                35 * Math.PI / 180, 10 * Math.PI / 180, RoverSpec.BladeRake);
        public static readonly long BucketSize = (long)(RoverSpec.Bucket / SoilLayer.VolumeStep);

        const int SunEvery = 50;              // Ticks between checks for shadow while awake.
        const long AwakeTick = 20, AsleepTick = 30000;   // Milliseconds.

        readonly IGround ground;
        readonly Sky sky;
        SunState sun;
        readonly double[] loads = new double[4], entries = new double[4];
        RoverState state;

        public RoverState State => state;
        public IGround Ground => ground;
        public SoilLayer Soil { get; }

        public Simulation(IGround ground, double x, double y, double headingX, double headingY)
            : this(ground, null, new SoilLayer(ground),
                   new RoverState { X = x, Y = y, HeadingX = headingX, HeadingY = headingY, Charge = Power.Capacity }) { }

        /// <summary>Starts at rest from the place, cargo, date, battery and mission in a state.</summary>
        /// <param name="sky">Leave out to simulate a rover in the dark whose battery never drains.</param>
        public Simulation(IGround ground, Sky sky, SoilLayer soil, RoverState from)
        {
            this.ground = ground;
            this.sky = sky;
            Soil = soil;
            double length = Math.Sqrt(from.HeadingX * from.HeadingX + from.HeadingY * from.HeadingY);
            state = new RoverState
            {
                X = from.X, Y = from.Y, HeadingX = from.HeadingX / length, HeadingY = from.HeadingY / length,
                BladeDepth = RoverSpec.BladeRaised, Bucket = from.Bucket, Ground = soil.Fingerprint,
                Time = from.Time, Charge = from.Charge,
                Mission = from.Mission, Deadline = from.Deadline, Sample = from.Sample, Delivered = from.Delivered
            };
            if (ground.StateAround(state.X, state.Y, Margin) != GroundState.Ready)
                throw new InvalidOperationException("The ground at the start is not loaded.");
            Stand();
            LookAtSun();
        }

        /// <summary>Whether the next tick has the ground it needs. If not, wait without ticking.</summary>
        public bool CanStep => ground.StateAround(state.X, state.Y, Margin) != GroundState.Loading;

        public double Mass => RoverSpec.Mass + state.Bucket * SoilLayer.VolumeStep * SoilDensity;

        public void Step(RoverInput input)
        {
            if (state.BatteryEmpty)
                input = default;
            else if (input.Tool == Tool.Sleep)
                input = new RoverInput(0, 0, Tool.Sleep);
            state.Asleep = input.Tool == Tool.Sleep && state.RimSpeed == 0 && state.Speed == 0 && state.Drift == 0
                           && state.BladeDepth == RoverSpec.BladeRaised;
            if (!state.Asleep)
                Move(input);
            state.Tick++;
            state.Time += state.Asleep ? AsleepTick : AwakeTick;
            if (state.Asleep || state.Tick % SunEvery == 0)
                LookAtSun();
            UsePower(input.Tool);
            Mission.Judge(ref state);
        }

        /// <summary>Changes the date. For exploring, not for recorded sessions.</summary>
        public void SetTime(long time)
        {
            state.Time = time;
            LookAtSun();
        }

        void LookAtSun()
        {
            if (sky == null)
                return;
            sun = sky.At(state.Time);
            state.Sunlit = sky.Visible(sun, state.X, state.Y, state.Height + Power.PanelHeight);
        }

        void UsePower(Tool tool)
        {
            if (sky == null || state.BatteryEmpty)
            {
                state.Solar = state.Load = 0;
                return;
            }
            state.Solar = Power.Solar(sun, state);
            state.Load = Power.Load(state, tool);
            double hours = (state.Asleep ? AsleepTick : AwakeTick) / 3600000.0;
            state.Charge = Math.Max(0, Math.Min(Power.Capacity, state.Charge + (state.Solar - state.Load) * hours));
        }

        void Move(RoverInput input)
        {
            double change = Acceleration * Dt, target = input.Throttle / 100.0 * TopSpeed;
            state.RimSpeed += Math.Max(-change, Math.Min(change, target - state.RimSpeed));

            MoveBlade(input.Tool);
            Accelerate();
            Travel(input.Steer / 100.0 / TightestTurn);
            if (input.Tool == Tool.Dig)
                Cut();
            else if (input.Tool == Tool.Dump)
                Dump();
            PressTracks();
            Soil.Settle();
            state.Ground = Soil.Fingerprint;
            Stand();
        }

        /// <summary>Works out the forces on the wheels and the speeds they lead to.</summary>
        void Accelerate()
        {
            double grade = state.Pitch * state.Pitch + state.Roll * state.Roll, mass = Mass;
            double steep = 1 / Math.Sqrt(1 + grade), weight = mass * Gravity * steep;
            double downhill = -weight * state.Pitch, sideways = -weight * state.Roll;

            if (state.RimSpeed == 0 && Math.Abs(state.Speed) < Creep && Math.Abs(state.Drift) < Creep
                && grade < HoldingGrade * HoldingGrade)
            {
                state.Speed = state.Drift = state.Power = state.Slip = 0;
                state.DigForce = 0;
                Loads(weight);
                Sink(0, 0);
                return;
            }

            Loads(weight);
            Slip(state.Speed, state.Drift, out double slip, out double side, out _, out _);
            Sink(slip, side);
            state.Slip = slip;
            Pull(state.Speed, state.Drift, out double along, out double across, out double torque);

            double depth = state.BladeDepth > -Raised ? CutDepth() : 0;
            state.DigForce = depth > 0 && state.Speed > 0 ? Blade.Force(depth) * Math.Min(1, state.Speed / Creep) : 0;
            along += downhill - state.DigForce;
            across += sideways;

            // Forces change steeply with speed, so step with their slope taken into account.
            const double nudge = 1e-4;
            Pull(state.Speed + nudge, state.Drift, out double along2, out _, out _);
            Pull(state.Speed, state.Drift + nudge, out _, out double across2, out _);
            double alongSlope = Math.Min(0, (along2 + downhill - state.DigForce - along) / nudge);
            double acrossSlope = Math.Min(0, (across2 + sideways - across) / nudge);
            state.Speed += Dt * along / (mass - Dt * alongSlope);
            state.Drift += Dt * across / (mass - Dt * acrossSlope);
            state.Power = torque * state.RimSpeed / RoverSpec.WheelRadius;
        }

        /// <summary>Shares the weight between wheels. Slopes shift it downhill.</summary>
        void Loads(double weight)
        {
            double forward = 0.5 - state.Pitch * RoverSpec.CenterOfMass / RoverSpec.Wheelbase;
            double right = 0.5 - state.Roll * RoverSpec.CenterOfMass / RoverSpec.Track;
            forward = Math.Max(0.05, Math.Min(0.95, forward));
            right = Math.Max(0.05, Math.Min(0.95, right));
            for (int i = 0; i < 4; i++)
                loads[i] = weight * (i < 2 ? forward : 1 - forward) * (i % 2 == 1 ? right : 1 - right);
        }

        void Sink(double slip, double side)
        {
            state.Sinkage = 0;
            for (int i = 0; i < 4; i++)
            {
                entries[i] = Wheel.Entry(loads[i], slip, side);
                state.Sinkage += Wheel.Sinkage(entries[i]) / 4;
            }
        }

        /// <summary>
        /// Slip along and across the wheels. Every wheel steers along its own path and turns at the
        /// matching speed, so all four share the same slip.
        /// </summary>
        void Slip(double speed, double drift, out double slip, out double side, out double direction, out double fade)
        {
            double rim = state.RimSpeed, fastest = Math.Max(Math.Abs(rim), Math.Abs(speed));
            direction = (Math.Abs(rim) >= Math.Abs(speed) ? rim : speed) < 0 ? -1 : 1;
            double reference = Math.Max(fastest, Creep);
            slip = Math.Max(-1, Math.Min(1, direction * (rim - speed) / reference));
            side = drift / reference;
            fade = fastest / reference;
        }

        void Pull(double speed, double drift, out double along, out double across, out double torque)
        {
            Slip(speed, drift, out double slip, out double side, out double direction, out double fade);
            along = across = torque = 0;
            for (int i = 0; i < 4; i++)
            {
                WheelForces f = Wheel.Forces(entries[i], slip, side);
                along += direction * fade * f.Pull;
                across += f.Side;
                torque += direction * f.Torque;
            }
        }

        void Travel(double curve)
        {
            // Turn by an exact rotation built from the half-angle, which needs no sine or cosine.
            double half = curve * state.Speed * Dt / 2;
            double scale = 1 / (1 + half * half);
            double cos = (1 - half * half) * scale, sin = 2 * half * scale;
            double hx = state.HeadingX * cos + state.HeadingY * sin;
            double hy = state.HeadingY * cos - state.HeadingX * sin;
            double length = Math.Sqrt(hx * hx + hy * hy);
            state.HeadingX = hx / length;
            state.HeadingY = hy / length;

            double along = state.Speed * Dt / Math.Sqrt(1 + state.Pitch * state.Pitch);
            double across = state.Drift * Dt / Math.Sqrt(1 + state.Roll * state.Roll);
            double x = state.X + state.HeadingX * along + state.HeadingY * across;
            double y = state.Y + state.HeadingY * along - state.HeadingX * across;
            if (ground.StateAround(x, y, Margin) == GroundState.Outside)
            {
                state.Speed = state.Drift = 0;
                return;
            }
            state.X = x;
            state.Y = y;
            state.Distance += Math.Abs(state.Speed) * Dt;
        }

        void MoveBlade(Tool tool)
        {
            double target = tool == Tool.Dig && state.Bucket < BucketSize ? RoverSpec.DeepestCut : RoverSpec.BladeRaised;
            double step = BladeSpeed * Dt;
            state.BladeDepth += Math.Max(-step, Math.Min(step, target - state.BladeDepth));
        }

        /// <summary>Height of the blade's edge, or of the ground plane under the wheels, at a place on the rover.</summary>
        double PlaneAt(double forward, double right) =>
            state.Height + state.Pitch * forward + state.Roll * right;

        double CutDepth()
        {
            // Just ahead of the edge, where the soil is still uncut.
            const double ahead = RoverSpec.BladeForward + 0.12;
            double sum = 0;
            for (int i = -1; i <= 1; i++)
            {
                double right = i * 0.4 * RoverSpec.BladeWidth;
                Place(ahead, right, out double x, out double y);
                sum += Math.Max(0, ground.Height(x, y) + Soil.Surface(x, y) - PlaneAt(ahead, right) + state.BladeDepth);
            }
            return sum / 3;
        }

        void Place(double forward, double right, out double x, out double y)
        {
            x = state.X + state.HeadingX * forward + state.HeadingY * right;
            y = state.Y + state.HeadingY * forward - state.HeadingX * right;
        }

        /// <summary>Calls an action for each soil grid point in a rectangle fixed to the rover.</summary>
        void ForEachPoint(double back, double front, double halfWidth, Action<int, int, double, double> action, double center = 0)
        {
            Place((back + front) / 2, center, out double midX, out double midY);
            double reach = Math.Sqrt((front - back) * (front - back) / 4 + halfWidth * halfWidth);
            int col1 = SoilLayer.Index(midX + reach), row1 = SoilLayer.Index(midY + reach);
            for (int row = SoilLayer.Index(midY - reach); row <= row1; row++)
                for (int col = SoilLayer.Index(midX - reach); col <= col1; col++)
                {
                    double dx = col * SoilLayer.Cell - state.X, dy = row * SoilLayer.Cell - state.Y;
                    double forward = dx * state.HeadingX + dy * state.HeadingY, right = dx * state.HeadingY - dy * state.HeadingX;
                    if (forward >= back && forward < front && Math.Abs(right - center) <= halfWidth)
                        action(col, row, forward, right);
                }
        }

        void Cut()
        {
            if (state.BladeDepth <= -Raised)
                return;
            ForEachPoint(RoverSpec.BladeForward - 0.05, RoverSpec.BladeForward + 0.05, RoverSpec.BladeWidth / 2, (col, row, forward, right) =>
            {
                double extra = Soil.Height(col, row) - PlaneAt(forward, right) + state.BladeDepth;
                if (extra <= 0)
                    return;
                int steps = (int)Math.Min(extra * SoilLayer.PerMeter, BucketSize - state.Bucket);
                Soil.Move(col, row, -steps);
                state.Bucket += steps;
                if (Mission.AtSite(state))
                    state.Sample += steps;
            });
        }

        void Dump()
        {
            int points = 0;
            const double back = RoverSpec.BladeForward + 0.05, front = back + 0.2, half = RoverSpec.BladeWidth / 2 - 0.05;
            ForEachPoint(back, front, half, (col, row, forward, right) => points++);
            long left = Math.Min(state.Bucket, (long)(DumpRate * Dt / SoilLayer.VolumeStep));
            if (left == 0)
                return;
            // The bucket is mixed, so the sample leaves in proportion.
            long sample = state.Sample * left / state.Bucket;
            state.Sample -= sample;
            if (Mission.AtBase(state))
                state.Delivered += sample;
            state.Bucket -= left;
            ForEachPoint(back, front, half, (col, row, forward, right) =>
            {
                int share = (int)(left / points--);
                Soil.Move(col, row, share);
                left -= share;
            });
        }

        void PressTracks()
        {
            for (int i = 0; i < 4; i++)
            {
                double forward = (i < 2 ? 1 : -1) * RoverSpec.Wheelbase / 2, right = (i % 2 == 1 ? 1 : -1) * RoverSpec.Track / 2;
                int depth = (int)(Wheel.Sinkage(entries[i]) * SoilLayer.PerMeter);
                ForEachPoint(forward - 0.05, forward + 0.05, RoverSpec.WheelWidth / 2, (col, row, f, r) => Soil.Press(col, row, depth), right);
            }
        }

        /// <summary>Rests the wheels on the ground.</summary>
        void Stand()
        {
            double At(double forward, double right)
            {
                Place(forward * RoverSpec.Wheelbase / 2, right * RoverSpec.Track / 2, out double x, out double y);
                return ground.Height(x, y) + Soil.Support(x, y);
            }
            double frontLeft = At(1, -1), frontRight = At(1, 1), backLeft = At(-1, -1), backRight = At(-1, 1);
            state.Height = (frontLeft + frontRight + backLeft + backRight) / 4 - state.Sinkage;
            state.Pitch = (frontLeft + frontRight - backLeft - backRight) / (2 * RoverSpec.Wheelbase);
            state.Roll = (frontRight + backRight - frontLeft - backLeft) / (2 * RoverSpec.Track);
        }
    }
}
