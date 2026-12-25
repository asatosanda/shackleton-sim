using System;
using System.Collections.Generic;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>Runs the simulation at its fixed rate, and records and replays it.</summary>
    public sealed class Session : MonoBehaviour
    {
        const int MostTicksPerFrame = 10;

        public TerrainView Terrain;

        /// <summary>Driver input for the next ticks, set by the camera rig.</summary>
        public RoverInput Input;
        public RoverState State { get; private set; }
        public bool Running => simulation != null;
        public SoilLayer Soil => simulation?.Soil;
        public double Mass => simulation.Mass;
        public bool Recording => recording != null;
        public bool Replaying => replay != null;
        public string Message { get; private set; } = "";

        Simulation simulation;
        Recording recording, last, replaySource;
        IEnumerator<RoverInput> replay;
        RoverState previous;
        double owed;

        void Update()
        {
            if (Terrain.Store == null)
                return;
            if (simulation == null)
            {
                if (WaitForGround(TerrainView.StartX, TerrainView.StartY))
                    return;
                // Face east, into the crater.
                simulation = new Simulation(Terrain.Store, TerrainView.StartX, TerrainView.StartY, 1, 0);
                previous = State = simulation.State;
            }
            if (!Terrain.Ready)
                return;

            owed = Math.Min(owed + Time.deltaTime, MostTicksPerFrame * Simulation.Dt);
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
            }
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
            if (Replaying && !replaySource.Matches(State))
                Finish($"Replay differs at tick {State.Tick}.");
        }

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
                recording = Core.Recording.Start(Terrain.Store, State, simulation.Soil, out simulation);
                previous = State = simulation.State;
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
            if (last == null)
            {
                Message = "Nothing to replay yet. Press R to record.";
                return;
            }
            // Going through text checks the saved file, not just what is in memory.
            replaySource = Core.Recording.Parse(last.Save());
            simulation = replaySource.CreateSimulation(Terrain.Store);
            previous = State = simulation.State;
            replay = replaySource.Inputs().GetEnumerator();
            Message = "Replaying.";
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
