using System;
using System.Collections.Generic;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>Runs the simulation at a multiple of real time, records and replays it, and starts missions.</summary>
    public sealed class Session : MonoBehaviour
    {
        public const int FastestRate = 8;
        const int MostTicksPerFrame = 10;
        const double MostMilliseconds = 12;   // Per frame, so that a slow computer still draws.
        // Local summer, with the start and much of the rim in sunlight.
        static readonly DateTime StartTime = new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc);

        public TerrainView Terrain;
        public Sunlight Sunlight;

        /// <summary>Driver input for the next ticks, set by the camera rig.</summary>
        public RoverInput Input;
        public RoverState State { get; private set; }
        public bool Running => simulation != null;
        public SoilLayer Soil => simulation?.Soil;
        /// <summary>How many times faster than real time the session runs.</summary>
        public int Rate { get; private set; } = 1;
        public bool Recording => recording != null;
        public bool Replaying => replay != null;
        public string Message { get; private set; } = "";

        Simulation simulation;
        Recording recording, last, replaySource;
        IEnumerator<RoverInput> replay;
        RoverState previous;
        /// <summary>Time the last frame spent on the simulation.</summary>
        public double SimulationMilliseconds { get; private set; }

        Telemetry log;
        bool missionWanted;
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        double owed;

        void Update()
        {
            if (Sunlight.Sky == null)
                return;
            if (simulation == null)
            {
                if (WaitForGround(TerrainView.StartX, TerrainView.StartY))
                    return;
                // Face east, into the crater.
                Use(new Simulation(Terrain.Store, Sunlight.Sky, new SoilLayer(Terrain.Store), new RoverState
                {
                    X = TerrainView.StartX, Y = TerrainView.StartY, HeadingX = 1,
                    Time = SunTable.ToMilliseconds(StartTime), Charge = Power.Capacity
                }));
            }
            if (missionWanted)
            {
                if (WaitForGround(Mission.BaseX, Mission.BaseY))
                    return;
                missionWanted = false;
                recording = Core.Recording.Start(Terrain.Store, Sunlight.Sky, Mission.Start(State.Time), null, out simulation);
                Use(simulation);
                log = new Telemetry(State);
                Message = "Mission started and recording.";
            }
            if (!Terrain.Ready)
                return;

            owed = Math.Min(owed + Time.deltaTime * Rate, MostTicksPerFrame * Rate * Simulation.Dt);
            clock.Restart();
            while (owed >= Simulation.Dt)
            {
                // Missing ground pauses the clock, so a slow download never changes the result.
                if (!simulation.CanStep)
                {
                    WaitForGround(simulation.State.X, simulation.State.Y);
                    owed = 0;
                    break;
                }
                owed -= Simulation.Dt;
                Tick();
                if (clock.Elapsed.TotalMilliseconds > MostMilliseconds)
                    owed %= Simulation.Dt;
            }
            SimulationMilliseconds = clock.Elapsed.TotalMilliseconds;
        }

        void Tick()
        {
            RoverInput input = Input;
            if (Replaying)
            {
                if (!replay.MoveNext())
                {
                    Finish($"Replay finished: all {State.Tick} ticks identical.");
                    return;
                }
                input = replay.Current;
            }
            previous = simulation.State;
            simulation.Step(input);
            State = simulation.State;
            recording?.Add(input, State);
            if (Recording || Replaying)
                log.Add(State);
            if (Replaying && !replaySource.Matches(State))
                Finish($"Replay differs at tick {State.Tick}.");
            else if (Recording && previous.Mission == MissionResult.Underway && State.Mission != MissionResult.Underway)
                ToggleRecording();
        }

        void Use(Simulation next)
        {
            simulation = next;
            previous = State = next.State;
        }

        /// <summary>Goes back to the base for a new mission, on the current date.</summary>
        public void StartMission()
        {
            if (!Running || Replaying)
                return;
            recording = null;
            missionWanted = true;
            Message = "Loading the base.";
        }

        /// <summary>Changes the date. Not while recording, because time then belongs to the record.</summary>
        public void MoveTime(TimeSpan by)
        {
            if (!Running || Recording || Replaying)
                return;
            simulation.SetTime(Sunlight.Limit(State.Time + (long)by.TotalMilliseconds));
            State = simulation.State;
        }

        public void ChangeRate() => Rate = Rate == FastestRate ? 1 : Rate * 2;

        public void SaveTelemetry() => Message = log == null
            ? "Nothing logged yet. Press M for the mission or R to record."
            : $"Telemetry saved to {SavedFile.Write("shackleton-telemetry.csv", log.Csv)}.";

        void Finish(string message)
        {
            replay = null;
            Message = message;
            Debug.Log(message);
        }

        public void ToggleRecording()
        {
            if (!Running || Replaying)
                return;
            if (!Recording)
            {
                recording = Core.Recording.Start(Terrain.Store, Sunlight.Sky, State, simulation.Soil, out simulation);
                Use(simulation);
                log = new Telemetry(State);
                Message = "Recording.";
                return;
            }
            recording.Finish(State);
            last = recording;
            recording = null;
            string place = SavedFile.Write("shackleton-recording.txt", last.Save());
            Message = $"Recorded {last.Ticks} ticks, saved to {place}.";
        }

        public void Replay()
        {
            if (!Running || Recording || Replaying)
                return;
            // Going through text checks the saved file, not just what is in memory. Without a recording,
            // this shows a mission that tools/mission played without graphics.
            replaySource = Core.Recording.Parse(last?.Save() ?? Resources.Load<TextAsset>("DemoMission").text);
            if (WaitForGround(replaySource.From.X, replaySource.From.Y))
            {
                Message = "Loading the ground. Press P again in a moment.";
                return;
            }
            Use(replaySource.CreateSimulation(Terrain.Store, Sunlight.Sky));
            log = new Telemetry(State);
            replay = replaySource.Inputs().GetEnumerator();
            Message = last == null ? "Showing the autopilot's mission. Press T to speed it up." : "Replaying.";
        }

        bool WaitForGround(double x, double y)
        {
            bool missing = false;
            for (int i = 0; i < 4; i++)
            {
                TileId id = Terrain.Store.TileAt(0, x + (i % 2 * 40 - 20), y + (i / 2 * 40 - 20));
                if (Terrain.Store.Exists(id))
                    missing |= Terrain.Request(id);
            }
            return missing;
        }

        /// <summary>Where to draw the rover: between the last two ticks, so motion is smooth.</summary>
        public void GetPose(out Vector3 position, out Quaternion rotation)
        {
            double t = Math.Min(1, owed / Simulation.Dt);
            RoverState a = previous, b = State;
            double x = a.X + (b.X - a.X) * t, y = a.Y + (b.Y - a.Y) * t, height = a.Height + (b.Height - a.Height) * t;
            double hx = a.HeadingX + (b.HeadingX - a.HeadingX) * t, hy = a.HeadingY + (b.HeadingY - a.HeadingY) * t;
            double pitch = a.Pitch + (b.Pitch - a.Pitch) * t, roll = a.Roll + (b.Roll - a.Roll) * t;
            position = Terrain.ScenePoint(x, y, height);
            Vector3 forward = Terrain.ScenePoint(x + hx, y + hy, height + pitch) - position;
            Vector3 right = Terrain.ScenePoint(x + hy, y - hx, height + roll) - position;
            rotation = Quaternion.LookRotation(forward, Vector3.Cross(forward, right));
        }
    }
}
