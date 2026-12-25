using System.Collections;
using System.Diagnostics;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>
    /// Opening the page with ?check=mission replays the autopilot's mission at full speed, checks it
    /// against the run without graphics, and logs the result. Nothing else happens during the check.
    /// </summary>
    public sealed class MissionCheck : MonoBehaviour
    {
        public TerrainView Terrain;
        public Sunlight Sunlight;

        IEnumerator Start()
        {
            if (!Application.absoluteURL.Contains("check=mission"))
                yield break;
            while (Sunlight.Sky == null)
                yield return null;
            Recording recording = Recording.Parse(Resources.Load<TextAsset>("DemoMission").text);
            for (int row = 0; row < Terrain.Store.Manifest.levels[0].tiles_y; row++)
                for (int col = 0; col < Terrain.Store.Manifest.levels[0].tiles_x; col++)
                    if (NearRoute(col, row))
                        while (Terrain.Request(new TileId(0, col, row)))
                            yield return null;

            Simulation simulation = recording.CreateSimulation(Terrain.Store, Sunlight.Sky);
            var log = new Telemetry(simulation.State);
            var clock = Stopwatch.StartNew();
            double spent = 0;
            foreach (RoverInput input in recording.Inputs())
            {
                simulation.Step(input);
                log.Add(simulation.State);
                if (!recording.Matches(simulation.State))
                {
                    UnityEngine.Debug.Log($"Mission check: different at tick {simulation.State.Tick}");
                    yield break;
                }
                if (clock.Elapsed.TotalMilliseconds < 1000)
                    continue;
                spent += clock.Elapsed.TotalMilliseconds;
                yield return null;
                clock.Restart();
            }
            spent += clock.Elapsed.TotalMilliseconds;
            RoverState end = simulation.State;
            UnityEngine.Debug.Log($"Mission check: {end.Mission}, all {end.Tick} ticks identical, {spent / end.Tick:0.000} ms per tick");
            SavedFile.Write("mission-check.csv", log.Csv);
        }

        bool NearRoute(int col, int row)
        {
            double width = Terrain.Store.Manifest.tile_cells * Terrain.Store.Manifest.levels[0].spacing_m;
            double west = Terrain.Store.Manifest.origin_x_m + col * width, south = Terrain.Store.Manifest.origin_y_m + row * width;
            const double margin = 200;
            return west < Mission.BaseX + margin && west + width > Mission.BaseX - margin
                && south < Mission.SiteY + margin && south + width > Mission.BaseY - margin;
        }
    }
}
