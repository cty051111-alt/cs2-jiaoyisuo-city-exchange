using System;
using System.Collections.Generic;
using System.IO;

namespace Exchange;

public enum Sector { Retail, Manufacturing, Office, Logistics }
public enum ListingStatus { Candidate, Listed, DelistingReview, Delisted, ListingReview, Suspended }

public sealed class Company
{
    public string Name { get; internal set; } = "";
    public Sector Sector { get; internal set; }
    public ListingStatus Status { get; internal set; }
    public int Price { get; internal set; } = 100;
    private readonly List<int> prices = new();
    public IReadOnlyList<int> Prices => prices;
    internal void RecordPrice()
    {
        prices.Add(Price);
        if (prices.Count > 60)
            prices.RemoveAt(0);
    }
    internal int FirstMonth;
    internal int? ListedMonth;
    internal int? LastCompleteListingMonth;
    internal int LastMonth;
    internal int WeakMonths;
    internal int? MissingSince;
    internal long? DelistedPeriod;
    public bool HasVerifiedAddress { get; internal set; }
    public bool QuoteSourceUnavailable { get; internal set; }
    public bool StateOwned { get; internal set; }
    public bool IsMissing => MissingSince.HasValue;
    internal long? PreviousProfit;
    public string? RetirementReason { get; internal set; }
    internal long PriceDay = long.MinValue;
    internal int DayOpeningPrice;
    internal decimal ExactPrice;
    internal decimal DayOpeningExact;
    internal int? LastMissingMonth;
    internal int MissingMonths;
    public bool InactiveOperations { get; internal set; }
    public bool IdentityConflict { get; internal set; }
}

public sealed class Market
{
    private readonly Dictionary<string, Company> companies = new();
    public IReadOnlyDictionary<string, Company> Companies => companies;
    private readonly HashSet<string> retiredIds = new();
    private long currentPeriod;
    public bool QuotesUnavailable { get; internal set; }
    internal const decimal DailyLimit = 0.05m;
    public void AdvanceClock(long period)
    {
        if (currentPeriod == period) return;
        currentPeriod = period;
        List<string>? expired = null;
        foreach (var pair in companies)
        {
            if (pair.Value.Status != ListingStatus.Delisted) continue;
            pair.Value.DelistedPeriod ??= period;
            if (period - pair.Value.DelistedPeriod.Value >= 7 * 48)
                (expired ??= new List<string>()).Add(pair.Key);
        }
        if (expired == null) return;
        foreach (var id in expired)
        {
            if (companies[id].RetirementReason != "sustainedLossAndUnderstaffing") retiredIds.Add(id);
            companies.Remove(id);
        }
    }

    public bool IsVisible(Company company) => company.Status != ListingStatus.Candidate;
    public static bool HasListing(Company company) => company.Status == ListingStatus.Listed || company.Status == ListingStatus.DelistingReview || company.Status == ListingStatus.Suspended;
    public static bool CanSell(Company company) => HasListing(company) && company.HasVerifiedAddress
        && !company.IsMissing && !company.QuoteSourceUnavailable && !company.InactiveOperations && !company.IdentityConflict;
    public static bool IsTrading(Company company) => CanSell(company) && company.WeakMonths < 2;

    public Ledger Ledger { get; } = new();

    public string Save()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(11);
        Ledger.Write(writer);
        writer.Write(companies.Count);
        foreach (var pair in companies)
        {
            var company = pair.Value;
            writer.Write(pair.Key);
            writer.Write(company.Name);
            writer.Write((int)company.Sector);
            writer.Write((int)company.Status);
            writer.Write(company.Price);
            writer.Write(company.FirstMonth);
            writer.Write(company.LastMonth);
            writer.Write(company.WeakMonths);
            writer.Write(company.MissingSince ?? int.MinValue);
            writer.Write(company.DelistedPeriod ?? long.MinValue);
            writer.Write(company.StateOwned);
            writer.Write(company.ListedMonth ?? int.MinValue);
            writer.Write(company.PriceDay);
            writer.Write(company.DayOpeningPrice);
            writer.Write(company.RetirementReason ?? "");
            writer.Write(company.LastCompleteListingMonth ?? int.MinValue);
            writer.Write(company.ExactPrice);
            writer.Write(company.DayOpeningExact);
            writer.Write(company.LastMissingMonth ?? int.MinValue);
            writer.Write(company.MissingMonths);
            writer.Write(company.PreviousProfit.HasValue);
            if (company.PreviousProfit is long profit)
                writer.Write(profit);
            writer.Write(company.Prices.Count);
            foreach (int price in company.Prices)
                writer.Write(price);
        }
        writer.Write(retiredIds.Count);
        foreach (var id in retiredIds) writer.Write(id);
        writer.Flush();
        return Convert.ToBase64String(stream.ToArray());
    }

    public static Market Load(string data)
    {
        using var stream = new MemoryStream(Convert.FromBase64String(data));
        using var reader = new BinaryReader(stream);
        int version = reader.ReadInt32();
        if (version < 1 || version > 11)
            throw new InvalidDataException("Unsupported exchange save version.");
        var market = new Market();
        market.Ledger.Read(reader);
        int count = reader.ReadInt32();
        if (count < 0 || count > 1_000_000)
            throw new InvalidDataException("Invalid exchange company count.");
        for (int index = 0; index < count; index++)
        {
            string id = reader.ReadString();
            var company = new Company
            {
                Name = reader.ReadString(),
                Sector = (Sector)reader.ReadInt32(),
                Status = (ListingStatus)reader.ReadInt32(),
                Price = reader.ReadInt32(),
                FirstMonth = reader.ReadInt32(),
                LastMonth = reader.ReadInt32(),
                WeakMonths = reader.ReadInt32(),

            };
            if (version >= 3)
            {
                int missing = reader.ReadInt32();
                company.MissingSince = missing == int.MinValue ? null : missing;
            }
            if (version >= 4)
            {
                long period = reader.ReadInt64();
                company.DelistedPeriod = period == long.MinValue ? null : period;
            }
            if (version >= 5) company.StateOwned = reader.ReadBoolean();
            if (version >= 6)
            {
                int listedMonth = reader.ReadInt32();
                company.ListedMonth = listedMonth == int.MinValue ? null : listedMonth;
            }
            else if (HasListing(company) || company.Status == ListingStatus.Delisted)
                company.ListedMonth = company.FirstMonth;
            if (version >= 8)
            {
                company.PriceDay = reader.ReadInt64();
                company.DayOpeningPrice = reader.ReadInt32();
            }
            if (version >= 9) company.RetirementReason = reader.ReadString();
            if (version >= 10)
            {
                int completeMonth = reader.ReadInt32();
                company.LastCompleteListingMonth = completeMonth == int.MinValue ? null : completeMonth;
            }
            if (version >= 11)
            {
                company.ExactPrice = reader.ReadDecimal();
                company.DayOpeningExact = reader.ReadDecimal();
                int missingMonth = reader.ReadInt32();
                company.LastMissingMonth = missingMonth == int.MinValue ? null : missingMonth;
                company.MissingMonths = reader.ReadInt32();
            }
            else
            {
                company.ExactPrice = company.Price;
                company.DayOpeningExact = company.DayOpeningPrice;
            }
            company.PreviousProfit = reader.ReadBoolean() ? reader.ReadInt64() : null;
            if (version < 10 && version >= 7 && company.Status == ListingStatus.ListingReview && company.PreviousProfit.HasValue)
                company.LastCompleteListingMonth = company.LastMonth;
            if (!Enum.IsDefined(typeof(Sector), company.Sector)
                || !Enum.IsDefined(typeof(ListingStatus), company.Status)
                || company.Price < 0 || !market.companies.TryAdd(id, company))
                throw new InvalidDataException("Invalid exchange company.");
            if (version >= 2)
            {
                int priceCount = reader.ReadInt32();
                if (priceCount < 0 || priceCount > 60)
                    throw new InvalidDataException("Invalid exchange price history.");
                int currentPrice = company.Price;
                for (int point = 0; point < priceCount; point++)
                {
                    company.Price = reader.ReadInt32();
                    if (company.Price <= 0)
                        throw new InvalidDataException("Invalid historical exchange price.");
                    company.RecordPrice();
                }
                company.Price = currentPrice;
            }
        }
        if (version >= 5)
        {
            int retiredCount = reader.ReadInt32();
            if (retiredCount < 0 || retiredCount > 1_000_000)
                throw new InvalidDataException("Invalid retired company count.");
            for (int i = 0; i < retiredCount; i++)
                market.retiredIds.Add(reader.ReadString());
        }
        if (stream.Position != stream.Length)
            throw new InvalidDataException("Unexpected data at the end of the exchange save.");
        return market;
    }

    // The caller supplies a stable company ID and one sample per complete game month.
    public void Observe(string id, string name, Sector sector, int month,
        int averageEmployees, int averageCapacity, long? operatingProfit, bool initialSurvey = false, long? operatingRevenue = null, bool stateOwned = false, bool hasVerifiedAddress = false)
    {
        if (retiredIds.Contains(id)) return;
        if (!companies.TryGetValue(id, out var company))
        {
            company = new Company { FirstMonth = month, LastMonth = month - 1 };
            companies.Add(id, company);
        }
        if (company.Status == ListingStatus.Delisted || month < company.LastMonth)
            return;

        company.StateOwned = stateOwned;
        company.HasVerifiedAddress = hasVerifiedAddress;
        company.MissingSince = null;
        company.LastMissingMonth = null;
        company.MissingMonths = 0;
        if (month == company.LastMonth && (!initialSurvey || company.Status != ListingStatus.Candidate))
        {
            company.Name = name;
            company.Sector = sector;
            if (!initialSurvey && company.Status == ListingStatus.ListingReview && hasVerifiedAddress
                && MeetsStaffing(sector, stateOwned, averageEmployees, averageCapacity)
                && operatingRevenue is long revenue && operatingProfit is long profit)
                RecordListingSample(company, month, averageEmployees, profit, revenue);
            return;
        }

        bool contiguous = month == company.LastMonth + 1;
        if (!contiguous)
        {
            company.FirstMonth = month;
            company.WeakMonths = 0;
            company.PreviousProfit = null;
        }
        company.Name = name;
        company.Sector = sector;
        bool qualifies = MeetsStaffing(sector, stateOwned, averageEmployees, averageCapacity);

        bool completeSample = hasVerifiedAddress && qualifies && operatingProfit.HasValue && operatingRevenue.HasValue;
        if (company.Status == ListingStatus.Candidate || company.Status == ListingStatus.ListingReview)
        {
            if (!hasVerifiedAddress || (!qualifies && (company.Status == ListingStatus.Candidate || (averageEmployees >= 0 && averageCapacity > 0))))
                company.Status = ListingStatus.Candidate;
            else
            {
                company.Status = ListingStatus.ListingReview;
                if (!initialSurvey && completeSample)
                    RecordListingSample(company, month, averageEmployees, operatingProfit.GetValueOrDefault(), operatingRevenue.GetValueOrDefault());
            }
        }
        else
        {
            bool staffingKnown = averageEmployees >= 0 && averageCapacity > 0;
            bool verifiedLoss = hasVerifiedAddress && operatingRevenue.HasValue && operatingProfit < 0;
            if (staffingKnown && qualifies)
                company.WeakMonths = 0;
            else if (staffingKnown && verifiedLoss)
                company.WeakMonths = Math.Min(2, company.WeakMonths + 1);
            else
                company.WeakMonths = 0;
            company.Status = company.WeakMonths >= 2 ? ListingStatus.DelistingReview : ListingStatus.Listed;
        }

        company.LastMonth = month;
        company.PreviousProfit = HasListing(company) ? operatingProfit
            : !initialSurvey && completeSample ? operatingProfit : null;
        if (HasListing(company) && company.Price > 0)
            company.RecordPrice();
    }

    private static void RecordListingSample(Company company, int month, int employees, long profit, long revenue)
    {
        if (company.LastCompleteListingMonth == month - 1)
        {
            company.ListedMonth = month;
            company.Price = InitialPrice(company.Sector, employees, profit, revenue);
            company.ExactPrice = company.Price;
            company.PriceDay = long.MinValue;
            company.DayOpeningExact = 0;
            company.Status = ListingStatus.Listed;
        }
        company.LastCompleteListingMonth = month;
    }

    public void ExcludePublicService(string id)
    {
        if (!companies.TryGetValue(id, out var company)) return;
        Ledger.Delist(id, company.Price);
        companies.Remove(id);
    }

    public void ObserveMissing(HashSet<string> observed, HashSet<string> confirmedDeleted, int month, HashSet<Sector>? reliableSectors = null)
    {
        var remove = new List<string>();
        foreach (var pair in companies)
        {
            var company = pair.Value;
            if (observed.Contains(pair.Key) || company.Status == ListingStatus.Delisted)
                continue;

            bool deleted = confirmedDeleted.Contains(pair.Key);
            if ((reliableSectors == null || reliableSectors.Contains(company.Sector)) && company.LastMonth < month && company.LastMissingMonth != month)
            {
                company.MissingSince ??= month;
                company.MissingMonths = company.LastMissingMonth == month - 1 ? company.MissingMonths + 1 : 1;
                company.LastMissingMonth = month;
            }
            if (!deleted && company.MissingMonths < 3) continue;
            if (HasListing(company))
                Delist(pair.Key, company, (int)Math.Round(company.Price / 10m, MidpointRounding.AwayFromZero),
                    deleted ? "entityDeleted" : "confirmedMonthlyAbsence");
            else
                remove.Add(pair.Key);
        }
        foreach (string id in remove)
            companies.Remove(id);
    }
    public void ConfirmBankruptcy(string id)
    {
        if (companies.TryGetValue(id, out var company) && company.Status != ListingStatus.Delisted)
            Delist(id, company, 0, "confirmedBankruptcy");
    }

    public void UpdateQuote(string id, decimal operatingChange)
    {
        if (!companies.TryGetValue(id, out var company)
            || !CanSell(company))
            return;

        ApplyMovement(company, Math.Clamp(operatingChange * 0.04m, -0.015m, 0.015m));
        company.RecordPrice();
    }

    public void Buy(string id, int shares) => Ledger.Buy(id, shares, GetTradingPrice(id, buying: true));
    public void Sell(string id, int shares) => Ledger.Sell(id, shares, GetTradingPrice(id));

    public void SellAll(string id)
    {
        if (!Ledger.Positions.TryGetValue(id, out var position))
            throw new InvalidOperationException("No shares to sell.");
        Sell(id, position.Shares);
    }

    public void SellPortfolio() => Ledger.Liquidate(id => !QuotesUnavailable && companies.TryGetValue(id, out var company) && CanSell(company) ? company.Price : (int?)null);

    private int GetTradingPrice(string id, bool buying = false)
    {
        if (QuotesUnavailable) throw new InvalidOperationException("Market quotes unavailable.");
        if (!companies.TryGetValue(id, out var company)
            || !(buying ? IsTrading(company) : CanSell(company)))
            throw new InvalidOperationException("Company is not trading.");
        return company.Price;
    }

    private void Delist(string id, Company company, int recoveryPrice, string reason)
    {
        Ledger.Delist(id, recoveryPrice);
        company.Price = recoveryPrice;
        company.Status = ListingStatus.Delisted;
        company.DelistedPeriod = currentPeriod;
        company.RetirementReason = reason;
    }

    private static int InitialPrice(Sector sector, int employees, long profit, long revenue)
    {
        int typicalSize = sector switch
        {
            Sector.Retail => 10,
            Sector.Manufacturing => 25,
            Sector.Office => 30,
            Sector.Logistics => 20,
            _ => throw new ArgumentOutOfRangeException(nameof(sector)),
        };
        double margin = Math.Clamp((double)profit / Math.Max(revenue, 1000L), -0.30, 0.50);
        double price = 100 * Math.Pow((double)employees / typicalSize, 0.60) * (1 + 0.50 * margin);
        return (int)Math.Round(Math.Clamp(price, 50, 500), MidpointRounding.AwayFromZero);
    }

    public static bool MeetsStaffing(Sector sector, bool stateOwned, int employees, int capacity)
    {
        if (employees <= 0 || capacity <= 0) return false;
        int typicalMinimum = stateOwned ? 6 : sector switch
        {
            Sector.Retail => 4, Sector.Manufacturing => 8, Sector.Office => 6, Sector.Logistics => 5,
            _ => 6,
        };
        return employees >= typicalMinimum && employees * 10L >= capacity * 7L;
    }
    private void ApplyMovement(Company company, decimal movement)
    {
        long day = currentPeriod / 48;
        if (company.ExactPrice <= 0) company.ExactPrice = company.Price;
        if (company.PriceDay != day || company.DayOpeningExact <= 0)
        {
            company.PriceDay = day;
            company.DayOpeningExact = company.ExactPrice;
            company.DayOpeningPrice = company.Price;
        }

        decimal minimum = Math.Max(1m, company.DayOpeningExact * (1 - DailyLimit));
        decimal maximum = Math.Min(1_000_000m, company.DayOpeningExact * (1 + DailyLimit));
        company.ExactPrice = Math.Clamp(company.ExactPrice * (1 + movement), minimum, maximum);
        company.Price = (int)Math.Round(company.ExactPrice, MidpointRounding.AwayFromZero);
    }
}
