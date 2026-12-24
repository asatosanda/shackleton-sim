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
        const string Header = "shackleton-recording 1";
        const int CheckEvery = 250;

        public string GroundDigest { get; private set; }
        public double StartX { get; private set; }
        public double StartY { get; private set; }
        public double HeadingX { get; private set; }
        public double HeadingY { get; private set; }
        public long Ticks { get; private set; }

        // Inputs are stored as runs: a value and how many ticks it was held.
        readonly List<(RoverInput input, int ticks)> runs = new List<(RoverInput, int)>();
        readonly SortedDictionary<long, ulong> checks = new SortedDictionary<long, ulong>();

        Recording() { }

        /// <summary>Starts a recording, and the fresh simulation that it describes.</summary>
        public static Recording Start(IGround ground, RoverState from, out Simulation simulation)
        {
            var recording = new Recording
            {
                GroundDigest = ground.Digest, StartX = from.X, StartY = from.Y,
                HeadingX = from.HeadingX, HeadingY = from.HeadingY
            };
            simulation = recording.CreateSimulation(ground);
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

        public Simulation CreateSimulation(IGround ground)
        {
            if (ground.Digest != GroundDigest)
                throw new InvalidOperationException($"This was recorded on terrain {GroundDigest}, not {ground.Digest}.");
            return new Simulation(ground, StartX, StartY, HeadingX, HeadingY);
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
            text.Append($"start {Exact(StartX)} {Exact(StartY)} {Exact(HeadingX)} {Exact(HeadingY)}\n");
            foreach (var run in runs)
                text.Append($"input {run.ticks} {run.input.Throttle} {run.input.Steer}\n");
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
            for (int i = 1; i < lines.Length - 1; i++)
            {
                string[] part = lines[i].Split(' ');
                switch (part[0])
                {
                    case "ground":
                        recording.GroundDigest = part[1];
                        break;
                    case "start":
                        recording.StartX = Number(part[1]);
                        recording.StartY = Number(part[2]);
                        recording.HeadingX = Number(part[3]);
                        recording.HeadingY = Number(part[4]);
                        break;
                    case "input":
                        int ticks = int.Parse(part[1], CultureInfo.InvariantCulture);
                        recording.runs.Add((new RoverInput(int.Parse(part[2], CultureInfo.InvariantCulture),
                                                           int.Parse(part[3], CultureInfo.InvariantCulture)), ticks));
                        recording.Ticks += ticks;
                        break;
                    case "check":
                        recording.checks[long.Parse(part[1], CultureInfo.InvariantCulture)] =
                            ulong.Parse(part[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new FormatException($"Unknown line in recording: {lines[i]}");
                }
            }
            return recording;
        }

        // The bits themselves, so no rounding can creep in through text.
        static string Exact(double value) => BitConverter.DoubleToInt64Bits(value).ToString("x16");
        static double Number(string text) =>
            BitConverter.Int64BitsToDouble(long.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }
}
