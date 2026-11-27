using System;
using System.Collections.Generic;
using System.Linq;

namespace Exchange.GameMod;

internal sealed class IndexSeries
{
    public List<IndexPoint> Points = new();

    public void Sample(long period, List<(double Weight, double Return)> members)
    {
        var previous = Points.LastOrDefault();
        if (members.Count == 0 || (previous != null && previous.period >= period))
            return;

        double level = previous?.price ?? 1000;
        double movement = 0;
        double remaining = 1;
        double weight = members.Sum(x => x.Weight);
        double cap = Math.Max(0.15, 1d / members.Count);
        foreach (var member in members.OrderByDescending(x => x.Weight))
        {
            double allocation = Math.Min(cap, remaining * member.Weight / weight);
            movement += allocation * member.Return;
            remaining -= allocation;
            weight -= member.Weight;
        }
        long firstPeriodToday = period / 48 * 48;
        double opening = Points.FindLast(point => point.period < firstPeriodToday)?.price ?? Points.FirstOrDefault()?.price ?? level;
        double limit = (double)Market.DailyLimit;
        double next = previous == null ? level : Math.Clamp(level * (1 + movement), Math.Min(level, opening * (1 - limit)), Math.Max(level, opening * (1 + limit)));
        Points.Add(new IndexPoint { period = period, price = next, count = members.Count });
        int expired = Points.FindIndex(point => point.period >= period - 366 * 48);
        if (expired > 0)
            Points.RemoveRange(0, expired);
    }

    public double? Change(long window)
    {
        var last = Points.LastOrDefault();
        if (last == null) return null;
        var reference = Points.FindLast(point => point.period <= last.period - window);
        return reference == null ? null : (last.price / reference.price - 1) * 100;
    }
}

internal sealed class IndexPoint
{
    public long period;
    public double price;
    public int count;
}
