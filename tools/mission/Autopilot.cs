using System;
using System.Collections.Generic;
using System.Linq;
using Shackleton.Core;

/// <summary>
/// Plays the mission by a fixed rule: charge to a chosen level while the Sun is up, drive to the
/// site, fill the bucket, drive back and dump. It sees only the rover's state and a planned route.
/// </summary>
public sealed class Autopilot
{
    enum Stage { Out, Dig, Back, Dump }

    const double LookAhead = 5, Throttle = 80;
    readonly List<(double x, double y)> there, back;
    readonly double leaveWith;
    Stage stage;
    bool charging = true;
    int at;
    RoverInput held;

    /// <param name="leaveWith">Battery needed before setting off, in watt-hours.</param>
    public Autopilot(List<(double x, double y)> route, double leaveWith)
    {
        there = route;
        back = Enumerable.Reverse(route).ToList();
        this.leaveWith = leaveWith;
    }

    /// <summary>Decides five times a second, which also keeps recordings short.</summary>
    public RoverInput Next(RoverState s)
    {
        if (s.Asleep || s.Tick % 10 == 0)
            held = Decide(s);
        return held;
    }

    RoverInput Decide(RoverState s)
    {
        if (charging)
        {
            if (s.Charge < leaveWith)
                return new RoverInput(0, 0, Tool.Sleep);
            charging = false;
        }
        switch (stage)
        {
            case Stage.Out:
                if (Follow(there, s, 6, out RoverInput go))
                    return go;
                stage = Stage.Dig;
                goto case Stage.Dig;
            case Stage.Dig:
                if (s.Bucket < Simulation.BucketSize)
                    return new RoverInput(30, 0, Tool.Dig);
                stage = Stage.Back;
                at = 0;
                goto case Stage.Back;
            case Stage.Back:
                if (Follow(back, s, 4, out RoverInput home))
                    return home;
                stage = Stage.Dump;
                goto default;
            default:
                return new RoverInput(0, 0, Tool.Dump);
        }
    }

    /// <summary>Steers toward a point a little ahead on the route. False once it is close to the end.</summary>
    bool Follow(List<(double x, double y)> route, RoverState s, double close, out RoverInput input)
    {
        double Distance(int i) => Math.Sqrt(Math.Pow(route[i].x - s.X, 2) + Math.Pow(route[i].y - s.Y, 2));
        input = default;
        if (Distance(route.Count - 1) < close)
            return false;
        while (at < route.Count - 1 && Distance(at) < LookAhead)
            at++;
        double dx = route[at].x - s.X, dy = route[at].y - s.Y;
        double forward = dx * s.HeadingX + dy * s.HeadingY, right = dx * s.HeadingY - dy * s.HeadingX;
        double turn = Math.Atan2(right, forward);
        // Slow down for sharp turns.
        input = new RoverInput((int)(Math.Abs(turn) > 0.6 ? Throttle / 2 : Throttle), 5 * (int)Math.Round(turn * 30));
        return true;
    }
}
