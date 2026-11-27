using System;
using System.Collections.Generic;
using System.IO;

namespace Exchange;

public sealed class Position
{
    public int Shares { get; internal set; }
    public decimal Cost { get; internal set; }
    public decimal AverageCost => Shares == 0 ? 0 : Cost / Shares;
}

public sealed class Ledger
{
    private readonly Dictionary<string, Position> positions = new();
    public IReadOnlyDictionary<string, Position> Positions => positions;
    public long Cash { get; private set; }
    public decimal RealizedProfit { get; private set; }
    public long TransferFees { get; private set; }

    internal void Write(BinaryWriter writer)
    {
        writer.Write(Cash);
        writer.Write(RealizedProfit);
        writer.Write(TransferFees);
        writer.Write(positions.Count);
        foreach (var pair in positions)
        {
            writer.Write(pair.Key);
            writer.Write(pair.Value.Shares);
            writer.Write(pair.Value.Cost);
        }
    }

    internal void Read(BinaryReader reader)
    {
        Cash = reader.ReadInt64();
        RealizedProfit = reader.ReadDecimal();
        TransferFees = reader.ReadInt64();
        int count = reader.ReadInt32();
        if (Cash < 0 || TransferFees < 0 || count < 0 || count > 1_000_000)
            throw new InvalidDataException("Invalid exchange balance or position count.");
        for (int index = 0; index < count; index++)
        {
            string id = reader.ReadString();
            var position = new Position { Shares = reader.ReadInt32(), Cost = reader.ReadDecimal() };
            if (position.Shares <= 0 || position.Cost <= 0 || !positions.TryAdd(id, position))
                throw new InvalidDataException("Invalid exchange position.");
        }
    }

    public static long TransferFee(long amount)
    {
        if (amount < 100) throw new ArgumentOutOfRangeException(nameof(amount));
        return amount / 100 + (amount % 100 == 0 ? 0 : 1);
    }

    public void TransferIn(long amount, Func<long, bool> debitTreasury)
    {
        long fee = TransferFee(amount);
        long nextCash = checked(Cash + (amount - fee));
        long nextFees = checked(TransferFees + fee);
        if (!debitTreasury(amount)) throw new InvalidOperationException("Treasury debit failed.");
        Cash = nextCash;
        TransferFees = nextFees;
    }

    public void TransferOut(long amount, Func<long, bool> creditTreasury)
    {
        TransferOut(amount, TransferFee(amount), creditTreasury);
    }

    public void TransferOutAll(Func<long, bool> creditTreasury)
    {
        if (Cash <= 1) throw new InvalidOperationException("Insufficient investment cash.");
        TransferOut(Cash, Cash / 100 + (Cash % 100 == 0 ? 0 : 1), creditTreasury);
    }

    private void TransferOut(long amount, long fee, Func<long, bool> creditTreasury)
    {
        if (Cash < amount) throw new InvalidOperationException("Insufficient investment cash.");
        long nextFees = checked(TransferFees + fee);
        if (!creditTreasury(amount - fee)) throw new InvalidOperationException("Treasury credit failed.");
        Cash -= amount;
        TransferFees = nextFees;
    }

    public void Buy(string companyId, int shares, int price)
    {
        ValidateTrade(shares, price);
        long cost = (long)shares * price;
        if (Cash < cost) throw new InvalidOperationException("Insufficient investment cash.");
        if (!positions.TryGetValue(companyId, out var position))
        {
            position = new Position();
            positions.Add(companyId, position);
        }
        position.Shares = checked(position.Shares + shares);
        position.Cost += cost;
        Cash -= cost;
    }

    public void Sell(string companyId, int shares, int price)
    {
        ValidateTrade(shares, price);
        if (!positions.TryGetValue(companyId, out var position) || position.Shares < shares)
            throw new InvalidOperationException("Insufficient shares.");
        Settle(companyId, position, shares, price);
    }

    public void Delist(string companyId, int recoveryPrice)
    {
        if (recoveryPrice < 0) throw new ArgumentOutOfRangeException(nameof(recoveryPrice));
        if (positions.TryGetValue(companyId, out var position))
            Settle(companyId, position, position.Shares, recoveryPrice);
    }

    internal void Liquidate(Func<string, int?> quote)
    {
        if (positions.Count == 0) throw new InvalidOperationException("No shares to sell.");
        long cash = Cash;
        decimal profit = RealizedProfit;
        var sold = new List<string>();
        foreach (var holding in positions)
        {
            if (quote(holding.Key) is not int price) continue;
            sold.Add(holding.Key);
            long proceeds = (long)holding.Value.Shares * price;
            cash = checked(cash + proceeds);
            profit += proceeds - holding.Value.Cost;
        }
        if (sold.Count == 0) throw new InvalidOperationException("No tradeable holdings.");
        foreach (string id in sold) positions.Remove(id);
        Cash = cash;
        RealizedProfit = profit;
    }

    private void Settle(string companyId, Position position, int shares, int price)
    {
        long proceeds = (long)shares * price;
        long nextCash = checked(Cash + proceeds);
        decimal basis = shares == position.Shares ? position.Cost : position.Cost * shares / position.Shares;
        decimal nextProfit = RealizedProfit + proceeds - basis;
        position.Shares -= shares;
        position.Cost -= basis;
        if (position.Shares == 0) positions.Remove(companyId);
        Cash = nextCash;
        RealizedProfit = nextProfit;
    }

    private static void ValidateTrade(int shares, int price)
    {
        if (shares <= 0) throw new ArgumentOutOfRangeException(nameof(shares));
        if (price <= 0) throw new ArgumentOutOfRangeException(nameof(price));
    }
}
