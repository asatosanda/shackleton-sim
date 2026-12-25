using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Shackleton.Core;
using UnityEngine;

namespace Shackleton.View
{
    /// <summary>
    /// Opening the page with ?check=speed measures frame times: standing still, then watching the
    /// autopilot's mission at normal and eight times speed. It shows the result and saves it as text.
    /// </summary>
    public sealed class SpeedCheck : MonoBehaviour
    {
        const float Settle = 3, Seconds = 15;

        public Session Session;
        public Sunlight Sunlight;

        /// <summary>What to show on screen, or null when no check was asked for.</summary>
        public string Report { get; private set; }

        readonly StringBuilder text = new StringBuilder();

        IEnumerator Start()
        {
            if (!Application.absoluteURL.Contains("check=speed"))
                yield break;
            Report = "Speed check: loading. Keep this tab in front.";
            while (!Sunlight.Ready || !Session.Running)
                yield return null;
            float loaded = Time.realtimeSinceStartup;
            text.AppendLine("Shackleton speed check");
            text.AppendLine($"{SystemInfo.graphicsDeviceName}, {Screen.width} x {Screen.height} pixels");
            text.AppendLine(FormattableString.Invariant($"Ready {loaded:0.0} s after the player started"));
            yield return Measure("Standing still");
            do
            {
                Session.Replay();
                yield return null;
            }
            while (!Session.Replaying);
            yield return Measure("Driving, 1x");
            while (Session.Rate != Session.FastestRate)
                Session.ChangeRate();
            yield return Measure("Driving, 8x");
            string place = SavedFile.Write("shackleton-speed.txt", text.ToString());
            Report = $"{text}Saved to {place}.";
            Debug.Log($"Speed check done\n{text}");
        }

        IEnumerator Measure(string name)
        {
            Report = $"Speed check: {name.ToLowerInvariant()}. Keep this tab in front.";
            yield return new WaitForSecondsRealtime(Settle);
            var frames = new List<float>();
            var simulation = new List<double>();
            long tick = Session.State.Tick;
            float end = Time.realtimeSinceStartup + Seconds, start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000);
                simulation.Add(Session.SimulationMilliseconds);
            }
            float seconds = Time.realtimeSinceStartup - start;
            frames.Sort();
            float At(double share) => frames[(int)(share * (frames.Count - 1))];
            text.AppendLine(FormattableString.Invariant(
                $"{name}: {frames.Count / seconds:0} fps. Frame ms: middle {At(0.5):0.0}, slowest 5% {At(0.95):0.0}, slowest 1% {At(0.99):0.0}, worst {At(1):0.0}. Simulation {simulation.Average():0.00} ms per frame, {(Session.State.Tick - tick) / seconds:0} ticks per second"));
        }
    }
}
