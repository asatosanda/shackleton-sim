using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Shackleton.Core
{
    /// <summary>
    /// Everything needed to repeat a session: the start, every input, and fingerprints of the state
    /// along the way. Saved as plain text.
    /// </summary>
    public sealed class Recording
    {
        const string Header = "shackleton-recording 3";
        const int CheckEvery = 250;

        public string GroundDigest { get; private set; }
        /// <summary>Fingerprint of the sun table, or "none" for a session without power.</summary>
        public string SunDigest { get; private set; }
        /// <summary>Only what a new simulation takes from it: place, cargo, date, battery and mission.</summary>
        public RoverState From { get; private set; }
        public long Ticks { get; private set; }

        // Inputs are stored as runs: a value and how many ticks it was held.
        readonly List<(RoverInput input, int ticks)> runs = new List<(RoverInput, int)>();
        // Soil already changed when the recording started: column, row, moved, rut.
        readonly List<(int col, int row, int moved, int rut)> soil = new List<(int, int, int, int)>();
        readonly SortedDictionary<long, ulong> checks = new SortedDictionary<long, ulong>();

        Recording() { }

        /// <summary>Starts a recording, and the fresh simulation that it describes.</summary>
        public static Recording Start(IGround ground, Sky sky, RoverState from, SoilLayer changed, out Simulation simulation)
        {
            var recording = new Recording
            {
                GroundDigest = ground.Digest, SunDigest = Digest(sky), From = from
            };
            if (changed != null)
                recording.soil.AddRange(changed.Changes());
            simulation = recording.CreateSimulation(ground, sky);
            recording.checks[0] = simulation.State.Hash();
            return recording;
        }

        /// <summary>Call after every tick.</summary>
        public void Add(RoverInput input, RoverState after)
        {
            int last = runs.Count - 1;
            if (last >= 0 && runs[last].input.Equals(input))
                runs[last] = (input, runs[last].ticks + 1);
            else
                runs.Add((input, 1));
            Ticks++;
            if (Ticks % CheckEvery == 0)
                checks[Ticks] = after.Hash();
        }

        public void Finish(RoverState final) => checks[Ticks] = final.Hash();

        static string Digest(Sky sky) => sky?.Digest ?? "none";

        public Simulation CreateSimulation(IGround ground, Sky sky)
        {
            if (ground.Digest != GroundDigest)
                throw new InvalidOperationException($"This was recorded on terrain {GroundDigest}, not {ground.Digest}.");
            if (Digest(sky) != SunDigest)
                throw new InvalidOperationException($"This was recorded with sun table {SunDigest}, not {Digest(sky)}.");
            var layer = new SoilLayer(ground);
            foreach (var point in soil)
                layer.Restore(point.col, point.row, point.moved, point.rut);
            return new Simulation(ground, sky, layer, From);
        }

        public IEnumerable<RoverInput> Inputs()
        {
            foreach (var run in runs)
                for (int i = 0; i < run.ticks; i++)
                    yield return run.input;
        }

        /// <summary>False if this tick was fingerprinted and the state differs from it.</summary>
        public bool Matches(RoverState state) => !checks.TryGetValue(state.Tick, out ulong hash) || hash == state.Hash();

        public string Save()
        {
            var text = new StringBuilder(Header).Append('\n');
            text.Append($"ground {GroundDigest}\n");
            text.Append($"sun {SunDigest}\n");
            text.Append($"start {Exact(From.X)} {Exact(From.Y)} {Exact(From.HeadingX)} {Exact(From.HeadingY)} {From.Bucket}\n");
            text.Append($"power {From.Time} {Exact(From.Charge)}\n");
            text.Append($"mission {(int)From.Mission} {From.Deadline} {From.Sample} {From.Delivered}\n");
            foreach (var point in soil)
                text.Append($"soil {point.col} {point.row} {point.moved} {point.rut}\n");
            foreach (var run in runs)
                text.Append($"input {run.ticks} {run.input.Throttle} {run.input.Steer} {(int)run.input.Tool}\n");
            foreach (var check in checks)
                text.Append($"check {check.Key} {check.Value:x16}\n");
            return text.Append("end\n").ToString();
        }

        public static Recording Parse(string text)
        {
            string[] lines = text.Replace("\r", "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 4 || lines[0] != Header || lines[lines.Length - 1] != "end")
                throw new FormatException("This is not a complete recording.");
            var recording = new Recording();
            var from = new RoverState();
            for (int i = 1; i < lines.Length - 1; i++)
            {
                string[] part = lines[i].Split(' ');
                switch (part[0])
                {
                    case "ground":
                        recording.GroundDigest = part[1];
                        break;
                    case "start":
                        from.X = Number(part[1]);
                        from.Y = Number(part[2]);
                        from.HeadingX = Number(part[3]);
                        from.HeadingY = Number(part[4]);
                        from.Bucket = Long(part[5]);
                        break;
                    case "sun":
                        recording.SunDigest = part[1];
                        break;
                    case "power":
                        from.Time = Long(part[1]);
                        from.Charge = Number(part[2]);
                        break;
                    case "mission":
                        from.Mission = (MissionResult)Whole(part[1]);
                        from.Deadline = Long(part[2]);
                        from.Sample = Long(part[3]);
                        from.Delivered = Long(part[4]);
                        break;
                    case "soil":
                        recording.soil.Add((Whole(part[1]), Whole(part[2]), Whole(part[3]), Whole(part[4])));
                        break;
                    case "input":
                        int ticks = Whole(part[1]);
                        recording.runs.Add((new RoverInput(Whole(part[2]), Whole(part[3]), (Tool)Whole(part[4])), ticks));
                        recording.Ticks += ticks;
                        break;
                    case "check":
                        recording.checks[Long(part[1])] =
                            ulong.Parse(part[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new FormatException($"Unknown line in recording: {lines[i]}");
                }
            }
            recording.From = from;
            return recording;
        }

        static long Long(string text) => long.Parse(text, CultureInfo.InvariantCulture);
        static int Whole(string text) => int.Parse(text, CultureInfo.InvariantCulture);

        // The bits themselves, so no rounding can creep in through text.
        static string Exact(double value) => BitConverter.DoubleToInt64Bits(value).ToString("x16");
        static double Number(string text) =>
            BitConverter.Int64BitsToDouble(long.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }
}
