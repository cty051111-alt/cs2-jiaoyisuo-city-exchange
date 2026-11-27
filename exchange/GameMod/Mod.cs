using Colossal.Logging;
using Colossal.Serialization.Entities;
using Game;
using Game.Modding;
using Game.UI;
using Colossal.UI.Binding;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Entities;

namespace Exchange.GameMod;

public sealed class Mod : IMod
{
    internal static readonly ILog Log = LogManager.GetLogger("Exchange");

    public void OnLoad(UpdateSystem updates)
    {
        Log.Info("Exchange loaded.");
        updates.UpdateAt<ExchangeSystem>(SystemUpdatePhase.GameSimulation);
        updates.UpdateAt<ExchangeBindings>(SystemUpdatePhase.UIUpdate);
    }

    public void OnDispose() { }
}

public partial class ExchangeSystem : GameSystemBase, ISerializable, IDefaultSerializable
{
    private CityAccess city = null!;
    private EntityQuery companies;
    private bool reported;
    private bool initialSurvey = true;
    private readonly Dictionary<string, string> lastListingStates = new();
    private int lastSample = int.MinValue;
    private long lastQuote = long.MinValue;
    internal Dictionary<string, CompanyMetrics> Metrics { get; } = new();
    internal IndexSeries[] Indices { get; private set; } = NewIndices();
    private static IndexSeries[] NewIndices() => Enumerable.Range(0, 5).Select(_ => new IndexSeries()).ToArray();
    internal Market Market { get; private set; } = new();
    internal CityAccess City => city;
    internal string FindListing(Entity entity) => city.FindListing(companies, Market, entity);
    internal (Entity Building, string District) Locate(string id) => city.LocateCompany(companies, id);

    protected override void OnCreate()
    {
        base.OnCreate();
        city = new CityAccess(World);
        companies = city.CreateCompanyQuery();
    }

    protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
    {
        base.OnGameLoadingComplete(purpose, mode);
        reported = false;
        lastQuote = long.MinValue;
        initialSurvey = true;
        lastListingStates.Clear();
    }

    protected override void OnUpdate()
    {
        if (!city.TryGetTreasury(out var treasury))
            return;

        long period = city.QuotePeriod;
        Market.AdvanceClock(period);
        int month = city.Month;
        bool monthlySample = month != lastSample;
        bool surveyCompleted = false;
        if ((monthlySample || initialSurvey) && !companies.IsEmptyIgnoreFilter)
        {
            city.SampleCompanies(companies, Market, month, initialSurvey);
            lastSample = month;
            initialSurvey = false;
            surveyCompleted = true;
        }

        if (period != lastQuote || surveyCompleted)
        {
            foreach (string id in Metrics.Keys.Where(id => !Market.Companies.ContainsKey(id)).ToArray())
                Metrics.Remove(id);
            Market.QuotesUnavailable = !city.SampleQuotes(companies, Market, Metrics);
            lastQuote = period;
            foreach (var pair in Market.Companies)
            {
                var company = pair.Value;
                if (!Market.IsVisible(company)) continue;
                string reason = company.RetirementReason ?? "";
                if (company.Status != ListingStatus.Delisted)
                    reason = company.Status == ListingStatus.ListingReview ? "awaitingMonthlyRecords"
                        : company.IsMissing ? "entityNotMatched"
                        : company.WeakMonths >= 2 ? "sustainedLossAndUnderstaffing"
                        : !company.HasVerifiedAddress ? "addressUnavailable"
                        : company.QuoteSourceUnavailable ? "financialOrEntityUnavailable" : "eligible";
                string snapshot = company.Status + ":" + reason;
                if (!lastListingStates.TryGetValue(pair.Key, out string previousState) || previousState != snapshot)
                {
                    Mod.Log.Info($"Listing {pair.Key} sector={company.Sector} {previousState ?? "new"} -> {snapshot}");
                    lastListingStates[pair.Key] = snapshot;
                }
            }
            foreach (string id in lastListingStates.Keys.Where(id => !Market.Companies.ContainsKey(id)).ToArray())
                lastListingStates.Remove(id);
            if (Market.QuotesUnavailable) return;
            var members = Indices.Select(_ => new List<(double Weight, double Return)>()).ToArray();
            foreach (var pair in Market.Companies)
            {
                var company = pair.Value;
                if (!global::Exchange.Market.CanSell(company)
                    || !Metrics.TryGetValue(pair.Key, out var metric) || metric.Quotes.Count == 0)
                    continue;
                int last = metric.Quotes.Count - 1;
                var quote = metric.Quotes[last];
                if (quote.period != period || !quote.price.HasValue) continue;
                int previous = last > 0 ? metric.Quotes[last - 1].price ?? quote.price.Value : quote.price.Value;
                var member = (Math.Sqrt(Math.Max(1, metric.Employees)), previous > 0 ? (double)quote.price.Value / previous - 1 : 0);
                members[0].Add(member);
                members[(int)company.Sector + 1].Add(member);
            }
            for (int i = 0; i < Indices.Length; i++)
                Indices[i].Sample(period, members[i]);
        }

        if (!reported)
        {
            var counts = city.CountEligibleCompanies(companies);
            Mod.Log.Info($"Treasury: {treasury.money}, unlimited: {treasury.m_Unlimited}. "
                + $"Staffing thresholds: retail {counts[0]}, manufacturing {counts[1]}, "
                + $"office {counts[2]}, logistics {counts[3]}.");
            reported = true;
        }
    }

    public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
    {
        writer.Write(lastSample);
        writer.Write(Newtonsoft.Json.JsonConvert.SerializeObject(new ExchangeSave
        {
            MarketData = Market.Save(),
            CompanyData = Metrics,
            Indices = Indices,
            QuoteHours = 1,
            QuoteMinutes = 30,
        }));
    }

    public void Deserialize<TReader>(TReader reader) where TReader : IReader
    {
        reader.Read(out int month);
        reader.Read(out string state);
        Metrics.Clear();
        Indices = NewIndices();
        if (state.StartsWith("{", StringComparison.Ordinal))
        {
            var saved = Newtonsoft.Json.JsonConvert.DeserializeObject<ExchangeSave>(state)
                ?? throw new InvalidOperationException("Invalid exchange save.");
            Market = Market.Load(saved.MarketData);
            if (saved.Indices?.Length == 5) Indices = saved.Indices;
            foreach (var company in saved.CompanyData)
            {
                if (saved.QuoteMinutes == 0)
                    foreach (var quote in company.Value.Quotes)
                        quote.period *= saved.QuoteHours == 0 ? 10 : 2;
                Metrics.Add(company.Key, company.Value);
            }
        }
        else
        {
            Market = Market.Load(state);
        }
        lastSample = month;
        lastQuote = long.MinValue;
    }

    public void SetDefaults(Context context)
    {
        Market = new Market();
        Metrics.Clear();
        Indices = NewIndices();
        lastSample = int.MinValue;
        lastQuote = long.MinValue;
    }
}

internal sealed class ExchangeSave
{
    public IndexSeries[]? Indices;
    public int QuoteHours;
    public int QuoteMinutes;
    public string MarketData = "";
    public Dictionary<string, CompanyMetrics> CompanyData = new();
}

public partial class ExchangeBindings : UISystemBase
{
    private const string Group = "exchange";
    private ExchangeSystem exchange = null!;
    private ValueBinding<string> state = null!;
    private ValueBinding<string> history = null!;
    private Market? historyMarket;
    private string? historyCompany;
    private ChartSample? lastHistorySample;
    private TradeSample? lastHistoryTrade;
    private IndexPoint? lastHistoryIndex;
    private ValueBinding<bool> open = null!;
    private ValueBinding<string> buildingListing = null!;
    private ValueBinding<string> requestedListing = null!;
    private Entity listingEntity;
    private float nextListingRefresh;
    private ValueBinding<string> status = null!;
    private ValueBinding<int> tradeReceipt = null!;
    private ValueBinding<int> transferReceipt = null!;
    private float nextRefresh;
    private string selectedCompany = "";
    private string selectedDistrict = "";
    private bool canLocate;
    private long locationPeriod = long.MinValue;

    public override GameMode gameMode => GameMode.Game;

    protected override void OnCreate()
    {
        base.OnCreate();
        exchange = World.GetOrCreateSystemManaged<ExchangeSystem>();
        AddBinding(open = new ValueBinding<bool>(Group, "open", false));
        AddBinding(state = new ValueBinding<string>(Group, "state", "{}"));
        AddBinding(history = new ValueBinding<string>(Group, "history", "{}"));
        AddBinding(status = new ValueBinding<string>(Group, "status", ""));
        AddBinding(tradeReceipt = new ValueBinding<int>(Group, "tradeReceipt", 0));
        AddBinding(transferReceipt = new ValueBinding<int>(Group, "transferReceipt", 0));
        AddBinding(new TriggerBinding<bool>(Group, "setOpen", SetOpen));
        AddBinding(buildingListing = new ValueBinding<string>(Group, "buildingListing", ""));
        AddBinding(requestedListing = new ValueBinding<string>(Group, "requestedListing", ""));
        AddBinding(new TriggerBinding<int, int>(Group, "inspectBuilding", (index, version) =>
        {
            listingEntity = new Entity { Index = index, Version = version };
            UpdateBuildingListing();
        }));
        AddBinding(new TriggerBinding(Group, "openBuildingListing", () =>
        {
            string id = exchange.FindListing(listingEntity);
            if (id.Length == 0) return;
            requestedListing.Update(id);
            SetOpen(true);
        }));
        AddBinding(new TriggerBinding(Group, "acknowledgeListing", () => requestedListing.Update("")));
        AddBinding(new TriggerBinding<string>(Group, "selectCompany", id =>
        {
            selectedCompany = id;
            status.Update("");
            var location = id.Length == 0 || id.StartsWith("index:", StringComparison.Ordinal) ? (Entity.Null, "") : exchange.Locate(id);
            locationPeriod = exchange.City.QuotePeriod;
            canLocate = location.Item1 != Entity.Null;
            selectedDistrict = location.Item2;
            if (open.value) Refresh();
        }));
        AddBinding(new TriggerBinding<string>(Group, "locateCompany", id =>
        {
            if (!open.value || id != selectedCompany) return;
            var location = exchange.Locate(id);
            if (location.Building != Entity.Null)
                exchange.City.FocusBuilding(location.Building);
            else
                status.Update(ExchangeText.LocationUnavailable);
        }));
        AddBinding(new TriggerBinding<int>(Group, "deposit", amount =>
            Execute(() => exchange.Market.Ledger.TransferIn(amount, exchange.City.DebitTreasury))));
        AddBinding(new TriggerBinding<int>(Group, "withdraw", amount =>
            Execute(() => exchange.Market.Ledger.TransferOut(amount, exchange.City.CreditTreasury))));
        AddBinding(new TriggerBinding(Group, "withdrawAll", () =>
            Execute(() => exchange.Market.Ledger.TransferOutAll(exchange.City.CreditTreasury))));
        AddBinding(new TriggerBinding<string, int>(Group, "buy", (id, shares) =>
            Execute(() => RecordTrade(id, true, () => exchange.Market.Buy(id, shares)), true)));
        AddBinding(new TriggerBinding<string, int>(Group, "sell", (id, shares) =>
            Execute(() => RecordTrade(id, false, () => exchange.Market.Sell(id, shares)), true)));
        AddBinding(new TriggerBinding<string>(Group, "sellAll", id =>
            Execute(() => RecordTrade(id, false, () => exchange.Market.SellAll(id)), true)));
        AddBinding(new TriggerBinding(Group, "sellPortfolio",
            () => Execute(() => RecordTrade(null, false, exchange.Market.SellPortfolio), true)));
    }

    private void RecordTrade(string? id, bool buy, Action trade)
    {
        var market = exchange.Market;
        var ids = id == null ? market.Ledger.Positions.Keys.ToArray() : new[] { id };
        var samples = ids.Select(key =>
        {
            int price = market.Companies.TryGetValue(key, out var company) ? company.Price : 0;
            market.Ledger.Positions.TryGetValue(key, out var holding);
            decimal change = price - (holding?.AverageCost ?? 0);
            return (Key: key, Sample: new TradeSample
            {
                period = exchange.City.CalendarTicks / (30d * TimeSpan.TicksPerMinute),
                price = price,
                kind = buy ? "buy" : change > 0 ? "gain" : change < 0 ? "loss" : "flat",
            });
        }).ToArray();
        trade();
        foreach (var item in samples)
        {
            if (id == null && market.Ledger.Positions.ContainsKey(item.Key)) continue;
            if (!exchange.Metrics.TryGetValue(item.Key, out var metrics))
                exchange.Metrics[item.Key] = metrics = new CompanyMetrics();
            metrics.Trades.RemoveAll(sample => sample.period < item.Sample.period - 366 * 48);
            metrics.Trades.RemoveAll(sample => sample.closed);
            item.Sample.closed = !market.Ledger.Positions.ContainsKey(item.Key);
            if (item.Sample.closed)
                metrics.Trades.Clear();
            metrics.Trades.Add(item.Sample);
        }
    }

    protected override void OnUpdate()
    {
        base.OnUpdate();
        if (listingEntity != Entity.Null && UnityEngine.Time.unscaledTime >= nextListingRefresh)
        {
            UpdateBuildingListing();
            nextListingRefresh = UnityEngine.Time.unscaledTime + 2f;
        }
        if (open.value && UnityEngine.Time.unscaledTime >= nextRefresh)
        {
            long period = exchange.City.QuotePeriod;
            if (selectedCompany.Length != 0 && !selectedCompany.StartsWith("index:", StringComparison.Ordinal)
                && period != locationPeriod)
            {
                locationPeriod = period;
                var location = exchange.Locate(selectedCompany);
                canLocate = location.Building != Entity.Null;
                selectedDistrict = location.District;
            }
            Refresh();
            nextRefresh = UnityEngine.Time.unscaledTime + 0.5f;
        }
    }

    private void UpdateBuildingListing()
    {
        string id = listingEntity == Entity.Null ? "" : exchange.FindListing(listingEntity);
        buildingListing.Update(id.Length == 0 ? "" : $"{listingEntity.Index}:{listingEntity.Version}:{id}");
    }

    private void SetOpen(bool visible)
    {
        open.Update(visible);
        status.Update("");
        if (visible) Refresh();
    }

    private void Execute(Action action, bool trade = false)
    {
        if (!open.value || !exchange.City.TryGetTreasury(out var treasury) || treasury.m_Unlimited)
            return;
        try
        {
            action();
            status.Update("");
            Refresh();
            if (trade) tradeReceipt.Update(unchecked(tradeReceipt.value + 1));
            else transferReceipt.Update(unchecked(transferReceipt.value + 1));
        }
        catch (ArgumentException)
        {
            status.Update(ExchangeText.InvalidAmount);
        }
        catch (InvalidOperationException)
        {
            status.Update(ExchangeText.OrderRejected);
        }
        catch (OverflowException)
        {
            status.Update(ExchangeText.InvalidAmount);
        }
    }

    private void Refresh()
    {
        if (!exchange.City.TryGetTreasury(out var treasury))
            return;
        var market = exchange.Market;
        var ledger = market.Ledger;
        exchange.Metrics.TryGetValue(selectedCompany, out var selectedMetrics);
        var samples = selectedMetrics?.Quotes;
        var latest = samples?.LastOrDefault();
        var latestTrade = selectedMetrics?.Trades.LastOrDefault();
        var index = selectedCompany.StartsWith("index:", StringComparison.Ordinal) && int.TryParse(selectedCompany.Substring(6), out int slot) && slot >= 0 && slot < exchange.Indices.Length ? exchange.Indices[slot] : null;
        var indexPoint = index?.Points.LastOrDefault();
        if (historyMarket != market || historyCompany != selectedCompany || lastHistorySample != latest
            || lastHistoryTrade != latestTrade || lastHistoryIndex != indexPoint)
        {
            historyMarket = market;
            historyCompany = selectedCompany;
            lastHistorySample = latest;
            lastHistoryTrade = latestTrade;
            lastHistoryIndex = indexPoint;
            market.Companies.TryGetValue(selectedCompany, out var selected);
            history.Update(Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                id = selectedCompany, quotes = (object?)index?.Points ?? samples, prices = selected?.Status == ListingStatus.ListingReview ? null : selected?.Prices, trades = selectedMetrics?.Trades,
            }));
        }
        state.Update(Newtonsoft.Json.JsonConvert.SerializeObject(new
        {
            title = ExchangeText.Title, treasury = treasury.money, unlimited = treasury.m_Unlimited,
            quotesUnavailable = market.QuotesUnavailable, calendarMonth = exchange.City.Month, canLocate, selectedDistrict, quotePeriod = exchange.City.QuotePeriod,
            indices = exchange.Indices.Select(series =>
            {
                var latestPoint = series.Points.LastOrDefault();
                return new { level = latestPoint?.price, day = series.Change(48), month = series.Change(30 * 48),
                    total = latestPoint == null ? (double?)null : (latestPoint.price / 1000 - 1) * 100,
                    count = latestPoint?.count ?? 0 };
            }),
            cash = ledger.Cash, realized = ledger.RealizedProfit, fees = ledger.TransferFees,
            sectors = Enum.GetValues(typeof(Sector)).Cast<Sector>().Select(ExchangeText.GetSector),
            labels = new { treasury = ExchangeText.Treasury, cash = ExchangeText.InvestmentCash,
                buy = ExchangeText.Buy, sell = ExchangeText.Sell, transfer = ExchangeText.Transfer,
                deposit = ExchangeText.Deposit, withdraw = ExchangeText.Withdraw, fee = ExchangeText.TransferFee,
                shares = ExchangeText.Shares, amount = ExchangeText.Amount, realized = ExchangeText.Realized,
                cost = ExchangeText.AverageCost, unrealized = ExchangeText.Unrealized, price = ExchangeText.Price,
                currentMonth = ExchangeText.CurrentMonth, listingProgress = ExchangeText.ListingProgress, lastQuote = ExchangeText.LastQuote, financialSample = ExchangeText.FinancialSample,
                sampleValid = ExchangeText.SampleValid, sampleLoss = ExchangeText.SampleLoss, sampleMissing = ExchangeText.QuoteUnavailable,
                entityDeleted = ExchangeText.EntityDeleted, monthlyAbsence = ExchangeText.MonthlyAbsence, sustainedLoss = ExchangeText.SustainedLoss, empty = ExchangeText.Empty, unlimited = ExchangeText.Unlimited, quotesUnavailable = ExchangeText.MarketQuotesUnavailable,
                stateOwned = ExchangeText.StateOwned, listingState = ExchangeText.ListingState, review = ExchangeText.ListingReview, referencePrice = ExchangeText.ReferencePrice,
                portfolio = ExchangeText.Portfolio, market = ExchangeText.Market, noHoldings = ExchangeText.NoHoldings,
                income = ExchangeText.Income, profit = ExchangeText.Profit, staffing = ExchangeText.Staffing,
                noHistory = ExchangeText.NoHistory, back = ExchangeText.Back, marketValue = ExchangeText.MarketValue,
                index = ExchangeText.Index, indexDay = ExchangeText.IndexDay, indexMonth = ExchangeText.IndexMonth, indexTotal = ExchangeText.IndexTotal,
                chart = ExchangeText.Chart, sellAll = ExchangeText.SellAll,
                sellPortfolio = ExchangeText.SellPortfolio, confirmPortfolio = ExchangeText.ConfirmPortfolio,
                withdrawAll = ExchangeText.WithdrawAll,
                locationUnavailable = ExchangeText.LocationUnavailable, awaitingQuote = ExchangeText.AwaitingQuote, locate = ExchangeText.Locate },
            companies = market.Companies.Where(x => market.IsVisible(x.Value)
                && (x.Value.HasVerifiedAddress || ledger.Positions.ContainsKey(x.Key) || x.Value.Status == ListingStatus.Delisted))
                .Select(x =>
                {
                    ledger.Positions.TryGetValue(x.Key, out var position);
                    exchange.Metrics.TryGetValue(x.Key, out var metrics);
                    int? previous = x.Value.PriceDay == exchange.City.QuotePeriod / 48 && x.Value.DayOpeningPrice > 0 ? x.Value.DayOpeningPrice : (int?)null;
                    bool sellable = global::Exchange.Market.CanSell(x.Value);
                    bool tradable = global::Exchange.Market.IsTrading(x.Value);
                    decimal? change = sellable && previous is int baseline && baseline > 0
                        ? (x.Value.Price - baseline) * 100m / baseline : null;
                    return new { id = x.Key, name = CityAccess.DisplayCompanyName(x.Value.Name, x.Key), sector = (int)x.Value.Sector,
                        price = x.Value.Status == ListingStatus.ListingReview ? (int?)null : x.Value.Price, change,
                        status = x.Value.Status == ListingStatus.Delisted ? ExchangeText.GetStatus(ListingStatus.Delisted)
                            : x.Value.Status == ListingStatus.ListingReview ? ExchangeText.GetStatus(ListingStatus.ListingReview)
                            : sellable && !tradable ? ExchangeText.GetStatus(ListingStatus.DelistingReview)
                            : tradable ? ExchangeText.GetStatus(ListingStatus.Listed) : ExchangeText.Halted,
                        haltReason = tradable || x.Value.Status == ListingStatus.Delisted ? null
                            : x.Value.Status == ListingStatus.ListingReview ? ExchangeText.ListingReview
                            : x.Value.IdentityConflict ? "Duplicate company ID / 企业编号冲突"
                            : x.Value.IsMissing ? ExchangeText.MissingCompany
                            : x.Value.InactiveOperations ? "No employees, revenue or profit / 无员工、营收和利润"
                            : !x.Value.HasVerifiedAddress ? ExchangeText.LocationUnavailable
                            : x.Value.WeakMonths >= 2 ? ExchangeText.StaffingHalt : ExchangeText.QuoteUnavailable,
                        marketVisible = (x.Value.HasVerifiedAddress && (x.Value.Status != ListingStatus.ListingReview || (metrics?.Employees >= 0 && metrics?.Capacity > 0))) || x.Value.Status == ListingStatus.Delisted, stateOwned = x.Value.StateOwned, listedMonth = x.Value.ListedMonth, tradable, sellable, awaitingQuote = tradable && !change.HasValue, review = !tradable && x.Value.Status != ListingStatus.Delisted, shares = position?.Shares ?? 0,
                        lastQuotePeriod = metrics?.Quotes.FindLast(q => q.price.HasValue)?.period,
                        lastSample = metrics?.LastSamplePeriod, lastCompleteListingMonth = x.Value.LastCompleteListingMonth, pendingListing = x.Value.Status == ListingStatus.ListingReview,
                        sampleStatus = metrics?.SampleStatus, sampleIncome = metrics?.LastSampleIncome, sampleProfit = metrics?.LastSampleProfit,
                        retirementReason = x.Value.RetirementReason, averageCost = position?.AverageCost ?? 0, income = metrics?.Income,
                        profit = metrics?.Profit, employees = metrics?.Employees >= 0 ? metrics.Employees : (int?)null, capacity = metrics?.Capacity > 0 ? metrics.Capacity : (int?)null };
                }),
        }));
    }
}

