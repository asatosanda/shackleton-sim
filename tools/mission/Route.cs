using System;
using System.Collections.Generic;
using Shackleton.Core;

/// <summary>Finds a gentle way between two places with A* on a 2 m grid of the real ground.</summary>
public static class Route
{
    const double Spacing = 2, Margin = 200, Steepest = 13 * Math.PI / 180;

    public static List<(double x, double y)> Plan(IGround ground, double fromX, double fromY, double toX, double toY)
    {
        double west = Math.Min(fromX, toX) - Margin, south = Math.Min(fromY, toY) - Margin;
        double width = Math.Max(Math.Abs(fromX - toX), Math.Abs(fromY - toY)) + 2 * Margin;
        int side = (int)(width / Spacing) + 1;
        var height = new double[side * side];
        ground.Heights(west, south, side, Spacing, height);
        int Cell(double x, double y) => (int)Math.Round((y - south) / Spacing) * side + (int)Math.Round((x - west) / Spacing);

        var cost = new double[side * side];
        for (int i = 0; i < cost.Length; i++)
        {
            int col = i % side, row = i / side;
            if (col == 0 || row == 0 || col == side - 1 || row == side - 1)
            {
                cost[i] = double.PositiveInfinity;
                continue;
            }
            double dx = (height[i + 1] - height[i - 1]) / (2 * Spacing), dy = (height[i + side] - height[i - side]) / (2 * Spacing);
            double slope = Math.Atan(Math.Sqrt(dx * dx + dy * dy)) / Steepest;
            cost[i] = slope > 1 ? double.PositiveInfinity : 1 + 6 * slope * slope;
        }

        int start = Cell(fromX, fromY), goal = Cell(toX, toY);
        var best = new double[side * side];
        Array.Fill(best, double.PositiveInfinity);
        var from = new int[side * side];
        var open = new PriorityQueue<int, double>();
        double Left(int i) => Spacing * Math.Sqrt(Math.Pow(i % side - goal % side, 2) + Math.Pow(i / side - goal / side, 2));
        best[start] = 0;
        from[start] = start;
        open.Enqueue(start, 0);
        while (open.TryDequeue(out int i, out _) && i != goal)
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int j = i + dy * side + dx;
                    if (j == i || double.IsInfinity(cost[j]))
                        continue;
                    double total = best[i] + Spacing * Math.Sqrt(dx * dx + dy * dy) * (cost[i] + cost[j]) / 2;
                    if (double.IsNaN(total) || total >= best[j])
                        continue;
                    best[j] = total;
                    from[j] = i;
                    open.Enqueue(j, total + Left(j));
                }
        if (double.IsInfinity(best[goal]))
            throw new InvalidOperationException("There is no way there on gentle enough ground.");

        var route = new List<(double x, double y)>();
        for (int i = goal; ; i = from[i])
        {
            route.Add((west + i % side * Spacing, south + i / side * Spacing));
            if (i == start)
                break;
        }
        route.Reverse();
        return route;
    }
}
