using Game.Buildings;
using Game.Areas;
using Game.Rendering;
using System.Collections.Generic;
using System;
using Game.City;
using Game.Common;
using Game.Companies;
using Game.Simulation;
using Game.Tools;
using Game.UI;
using Unity.Collections;
using Unity.Entities;

namespace Exchange.GameMod;

internal sealed class CityAccess
{
    private static string CompanyId(CompanyData company) =>
        company.m_RandomSeed.state.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static readonly bool DetailedDiagnostics = Environment.GetEnvironmentVariable("EXCHANGE_DIAGNOSTICS") == "1";
    private readonly EntityManager entities;
    private readonly CitySystem citySystem;
    private readonly TimeSystem time;
    private readonly NameSystem names;

    public CityAccess(World world)
    {
        entities = world.EntityManager;
        citySystem = world.GetOrCreateSystemManaged<CitySystem>();
        time = world.GetOrCreateSystemManaged<TimeSystem>();
        names = world.GetOrCreateSystemManaged<NameSystem>();
    }

    public bool TryGetTreasury(out PlayerMoney treasury)
    {
        Entity city = citySystem.City;
        if (!entities.Exists(city) || !entities.HasComponent<PlayerMoney>(city))
        {
            treasury = default;
            return false;
        }

        treasury = entities.GetComponentData<PlayerMoney>(city);
            return true;
    }

    public bool DebitTreasury(long amount)
    {
        if (amount <= 0 || amount > int.MaxValue || !TryGetTreasury(out var treasury)
            || treasury.m_Unlimited || treasury.money < amount)
            return false;

        treasury.Subtract((int)amount);
        entities.SetComponentData(citySystem.City, treasury);
            return true;
    }

    public bool CreditTreasury(long amount)
    {
        if (amount <= 0 || amount > int.MaxValue || !TryGetTreasury(out var treasury)
            || treasury.m_Unlimited || treasury.money > PlayerMoney.kMaxMoney - amount)
            return false;

        treasury.Add((int)amount);
        entities.SetComponentData(citySystem.City, treasury);
            return true;
    }

    public EntityQuery CreateCompanyQuery() => entities.CreateEntityQuery(new EntityQueryDesc
    {
        All = new[] { ComponentType.ReadOnly<CompanyData>() },
        None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() },
    });

    public (int Employees, int Capacity) ReadStaffing(Entity company) =>
        (entities.HasBuffer<Employee>(company) ? entities.GetBuffer<Employee>(company, true).Length : -1,
            entities.HasComponent<WorkProvider>(company) ? entities.GetComponentData<WorkProvider>(company).m_MaxWorkers : -1);

    private bool TryReadFinancials(Entity company, out long income, out long profit)
    {
        income = profit = 0;
        if (!entities.HasComponent<CompanyStatisticData>(company)) return false;
        var stats = entities.GetComponentData<CompanyStatisticData>(company);
        // Check before converting. A failed or invalid reading is not zero revenue or a loss.
        double revenueValue = stats.m_Income;
        double profitValue = stats.m_Profit;
        if (double.IsNaN(revenueValue) || double.IsNaN(profitValue)
            || revenueValue < 0 || revenueValue >= (double)long.MaxValue
            || profitValue < long.MinValue || profitValue >= (double)long.MaxValue)
            return false;
        income = (long)revenueValue;
        profit = (long)profitValue;
        return true;
    }
    public int Month
    {
        get
        {
            var date = time.GetCurrentDateTime();
            return date.Year * 12 + date.Month - 1;
        }
    }

    public long CalendarTicks => time.GetCurrentDateTime().Ticks;
    public long QuotePeriod => CalendarTicks / (30 * TimeSpan.TicksPerMinute);

    private Dictionary<string, Entity> UniqueCompanies(EntityQuery query)
    {
        using var companies = query.ToEntityArray(Allocator.Temp);
        var unique = new Dictionary<string, Entity>(companies.Length);
        foreach (var company in companies)
        {
            string id = CompanyId(entities.GetComponentData<CompanyData>(company));
            if (!unique.TryAdd(id, company))
                unique[id] = Entity.Null;
        }
        return unique;
    }

    public string FindListing(EntityQuery query, Market market, Entity selected)
    {
        if (!entities.Exists(selected)) return "";
        string match = "";
        bool ambiguous = false;
        foreach (var pair in UniqueCompanies(query))
        {
            if (pair.Value == Entity.Null || !market.Companies.TryGetValue(pair.Key, out var company)
                || !Market.HasListing(company)) continue;
            if (pair.Value == selected) return pair.Key;
            if (ResolveProperty(pair.Value) != selected) continue;
            if (match.Length != 0) ambiguous = true;
            match = pair.Key;
        }
        return ambiguous ? "" : match;
    }

    public (Entity Building, string District) LocateCompany(EntityQuery query, string id)
    {
        if (!UniqueCompanies(query).TryGetValue(id, out var company) || company == Entity.Null)
            return (Entity.Null, "");
        var matched = ResolveProperty(company);
        if (!entities.Exists(matched) || entities.HasComponent<Deleted>(matched)
            || !entities.HasComponent<Game.Objects.Transform>(matched))
            return (Entity.Null, "");
        var district = entities.HasComponent<CurrentDistrict>(matched)
            ? entities.GetComponentData<CurrentDistrict>(matched).m_District : Entity.Null;
        return (matched, entities.Exists(district) ? names.GetRenderedLabelName(district) : "");
    }

    private Entity ResolveProperty(Entity company)
    {
        Entity property = entities.HasComponent<PropertyRenter>(company) ? entities.GetComponentData<PropertyRenter>(company).m_Property : Entity.Null;
        for (int level = 0; level < 8 && entities.Exists(property) && !entities.HasComponent<Deleted>(property); level++)
        {
            if (entities.HasComponent<Building>(property) && entities.HasComponent<Game.Objects.Transform>(property))
                return property;
            if (!entities.HasComponent<Owner>(property)) break;
            property = entities.GetComponentData<Owner>(property).m_Owner;
        }
        return Entity.Null;
    }

    public void FocusBuilding(Entity building)
    {
        var camera = entities.World.GetOrCreateSystemManaged<CameraUpdateSystem>();
        var controller = camera.gamePlayController;
        if (controller == null) return;
        camera.activeCameraController = controller;
        controller.pivot = entities.GetComponentData<Game.Objects.Transform>(building).m_Position;
        controller.zoom = Math.Min(controller.zoom, 250f);
        entities.World.GetOrCreateSystemManaged<ToolSystem>().selected = building;
    }

    public bool SampleQuotes(EntityQuery query, Market market, Dictionary<string, CompanyMetrics> metrics)
    {
        var companies = UniqueCompanies(query);
        bool expectsQuotes = false;
        foreach (var listing in market.Companies.Values)
            if (Market.HasListing(listing) && listing.WeakMonths < 2 && !listing.IsMissing)
            {
                expectsQuotes = true;
                break;
            }

        bool hasQuoteSource = false;
        long period = QuotePeriod;
        foreach (var pair in market.Companies)
        {
            var company = pair.Value;
            company.IdentityConflict = companies.TryGetValue(pair.Key, out var matched) && matched == Entity.Null;
            company.QuoteSourceUnavailable = true;
            company.HasVerifiedAddress = false;
            if (Market.HasListing(company) && company.WeakMonths < 2) company.Status = ListingStatus.Suspended;
        }
        foreach (var pair in companies)
        {
            var entity = pair.Value;
            if (entity == Entity.Null) continue;
            string id = pair.Key;
            if (!market.Companies.TryGetValue(id, out var company)
                || company.Status == ListingStatus.Candidate || company.Status == ListingStatus.Delisted)
                continue;

            if (!metrics.TryGetValue(id, out var data))
            {
                data = new CompanyMetrics();
                metrics.Add(id, data);
            }
            (data.Employees, data.Capacity) = ReadStaffing(entity);


            bool hasPreviousQuote = data.Quotes.Count > 0;
            long? income = null;
            long? profit = null;
            Entity building = ResolveProperty(entity);
            if (TryReadFinancials(entity, out long revenue, out long earnings))
            {
                income = revenue;
                profit = earnings;
            }
            data.LastSamplePeriod = period;
            data.SampleStatus = !income.HasValue ? "financialUnavailable" : profit < 0 ? "loss" : "valid";
            data.LastSampleIncome = income;
            data.LastSampleProfit = profit;

            company.HasVerifiedAddress = building != Entity.Null;
            company.QuoteSourceUnavailable = !income.HasValue || !profit.HasValue;
            company.InactiveOperations = data.Employees == 0 && income == 0 && profit == 0;
            if (company.Status == ListingStatus.ListingReview && company.LastMonth == Month && income.HasValue && company.HasVerifiedAddress)
                market.Observe(id, company.Name, company.Sector, company.LastMonth, data.Employees, data.Capacity,
                    profit, operatingRevenue: income, stateOwned: company.StateOwned, hasVerifiedAddress: true);
            if (Market.HasListing(company) && company.WeakMonths < 2)
                company.Status = company.HasVerifiedAddress && !company.QuoteSourceUnavailable && !company.IsMissing && !company.InactiveOperations
                    ? ListingStatus.Listed : ListingStatus.Suspended;
            hasQuoteSource |= Market.CanSell(company);
            if (hasPreviousQuote && data.Quotes[data.Quotes.Count - 1].period >= period)
                continue;
            if (hasPreviousQuote && data.Quotes[data.Quotes.Count - 1].period < period && data.Quotes[data.Quotes.Count - 1].price.HasValue)
            {
                decimal trend = data.Profit is long previous && profit is long current
                    ? ((decimal)current - previous) / Math.Max(1_000m, Math.Abs((decimal)previous)) : 0;
                long? previousIncome = data.Quotes[data.Quotes.Count - 1].income;
                decimal marginChange = previousIncome is long oldIncome && data.Profit is long oldProfit && income is long newIncome && profit is long newProfit
                    ? newProfit / Math.Max(1_000m, Math.Abs((decimal)newIncome)) - oldProfit / Math.Max(1_000m, Math.Abs((decimal)oldIncome)) : 0;
                uint noise = unchecked((uint)period);
                foreach (char character in id)
                    noise = unchecked((noise ^ character) * 16777619u);
                noise = unchecked((noise ^ (noise >> 16)) * 0x7feb352du);
                decimal fluctuation = ((noise % 2001) - 1000m) / 20000m;
                decimal signal = trend * 0.55m + marginChange * 0.25m + fluctuation;
                int before = company.Price;
                market.UpdateQuote(id, signal);
                if (DetailedDiagnostics) Mod.Log.Info($"Quote {id} period={period} old={before} new={company.Price} profitChange={trend} marginChange={marginChange} noise={fluctuation}");
            }
            if (Market.CanSell(company) && (company.PriceDay != period / 48 || company.DayOpeningExact <= 0))
                market.UpdateQuote(id, 0);
            if (DetailedDiagnostics) Mod.Log.Info($"Sample {id} entity={entity} building={building} address={DescribeAddress(building)} sector={company.Sector} revenue={income} profit={profit} employees={data.Employees}/{data.Capacity} status={data.SampleStatus}");
            data.Profit = profit;
            data.Record(period, Exchange.Market.CanSell(company) ? company.Price : (int?)null, income);
            if (income is long observedIncome)
                data.Income.Add(observedIncome);
            if (data.Income.Count > 60)
                data.Income.RemoveAt(0);
        }
        return !expectsQuotes || hasQuoteSource;
    }

    private string DescribeAddress(Entity building) => building == Entity.Null ? "unverified"
        : names.GetRenderedLabelName(building) + " " + entities.GetComponentData<Game.Objects.Transform>(building).m_Position;

    public void SampleCompanies(EntityQuery query, Market market, int month, bool initialSurvey)
    {
        var companies = UniqueCompanies(query);
        int ambiguous = 0;
        int unclassified = 0;
        int transportAndIndustrial = 0;
        var healthy = new int[4];
        foreach (var pair in companies)
        {
            var company = pair.Value;
            if (company == Entity.Null)
            {
                ambiguous++;
                continue;
            }
            if (IsPublicServiceCompany(company))
            {
                market.ExcludePublicService(pair.Key);
                continue;
            }
            bool stateOwned = IsPlayerExtractor(company);
            if (entities.HasComponent<TransportCompany>(company) && entities.HasComponent<IndustrialCompany>(company)) transportAndIndustrial++;
            Sector? sector = GetSector(company);
            if (sector == null)
            {
                unclassified++;
                continue;
            }

            bool hasFinancials = TryReadFinancials(company, out long revenue, out long profit);
            bool hasAddress = ResolveProperty(company) != Entity.Null;
            if (hasFinancials && hasAddress) healthy[(int)sector.Value]++;
            var (employees, capacity) = ReadStaffing(company);
            market.Observe(pair.Key, names.GetRenderedLabelName(company), sector.Value,
                month, employees, capacity, hasFinancials ? profit : (long?)null, initialSurvey,
                hasFinancials ? revenue : (long?)null, stateOwned, hasAddress);
        }
        if (!initialSurvey && ambiguous < companies.Count)
        {
            using var deletedQuery = entities.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<CompanyData>(), ComponentType.ReadOnly<Deleted>() },
                None = new[] { ComponentType.ReadOnly<Temp>() },
            });
            using var deleted = deletedQuery.ToEntityArray(Allocator.Temp);
            var deletedIds = new HashSet<string>();
            var duplicateIds = new HashSet<string>();
            foreach (var entity in deleted)
            {
                string id = CompanyId(entities.GetComponentData<CompanyData>(entity));
                if (!deletedIds.Add(id)) duplicateIds.Add(id);
            }
            deletedIds.ExceptWith(duplicateIds);
            var listed = new int[4];
            foreach (var company in market.Companies.Values)
                if (Market.HasListing(company)) listed[(int)company.Sector]++;
            var reliableSectors = new HashSet<Sector>();
            for (int i = 0; i < healthy.Length; i++)
                if (healthy[i] > 0 && healthy[i] * 2L >= listed[i])
                    reliableSectors.Add((Sector)i);
            market.ObserveMissing(new HashSet<string>(companies.Keys), deletedIds, month, reliableSectors);
        }
        Mod.Log.Info($"Company scan: {companies.Count} IDs, {ambiguous} ambiguous IDs, {unclassified} unclassified entities, {transportAndIndustrial} with both transport and industrial markers.");
    }

    internal static string DisplayCompanyName(string name, string id)
    {
        const string assetPrefix = "Assets.NAME[";
        if (name.StartsWith(assetPrefix, StringComparison.OrdinalIgnoreCase) && name.EndsWith("]", StringComparison.Ordinal))
        {
            name = name.Substring(assetPrefix.Length, name.Length - assetPrefix.Length - 1).Replace('_', ' ');
            name = System.Text.RegularExpressions.Regex.Replace(name, "([a-z0-9])([A-Z])", "$1 $2");
        }
        int suffix = name.IndexOf(" (", StringComparison.Ordinal);
        if (suffix > 0) name = name.Substring(0, suffix).TrimEnd();
        if (string.IsNullOrWhiteSpace(name) || name.Equals("ASSETS", StringComparison.OrdinalIgnoreCase))
            name = ExchangeText.CompanyLabel;
        return uint.TryParse(id, out uint code) ? $"{name} · {code:X8}" : $"{name} · {ExchangeText.LegacyLabel}";
    }

    private bool IsPlayerExtractor(Entity company)
    {
        if (!entities.HasComponent<ExtractorCompany>(company)) return false;
        Entity property = entities.HasComponent<PropertyRenter>(company) ? entities.GetComponentData<PropertyRenter>(company).m_Property : Entity.Null;
        return entities.Exists(property) && (entities.HasComponent<ExtractorProperty>(property)
            || entities.HasComponent<ExtractorFacility>(property));
    }

    private bool IsPublicServiceCompany(Entity company)
    {
        Entity property = entities.HasComponent<PropertyRenter>(company) ? entities.GetComponentData<PropertyRenter>(company).m_Property : Entity.Null;
        return IsPublicService(company) || IsPublicService(property);
    }

    private bool IsPublicService(Entity entity) => entities.Exists(entity) &&
        (entities.HasComponent<Hospital>(entity) || entities.HasComponent<PoliceStation>(entity)
        || entities.HasComponent<FireStation>(entity) || entities.HasComponent<School>(entity)
        || entities.HasComponent<DeathcareFacility>(entity) || entities.HasComponent<GarbageFacility>(entity)
        || entities.HasComponent<WelfareOffice>(entity));

    private Sector? GetSector(Entity company)
    {
        if (entities.HasComponent<ExtractorCompany>(company)) return Sector.Manufacturing;
        if (entities.HasComponent<OfficeCompany>(company)) return Sector.Office;
        if (entities.HasComponent<CommercialCompany>(company)) return Sector.Retail;
        if (entities.HasComponent<IndustrialCompany>(company)) return Sector.Manufacturing;
        if (entities.HasComponent<TransportCompany>(company)) return Sector.Logistics;
        return null;
    }

    public int[] CountEligibleCompanies(EntityQuery query)
    {
        var counts = new int[4];
        foreach (var company in UniqueCompanies(query).Values)
        {
            if (company == Entity.Null || IsPublicServiceCompany(company)) continue;
            var (employees, capacity) = ReadStaffing(company);


            if (GetSector(company) is Sector sector && Market.MeetsStaffing(sector, IsPlayerExtractor(company), employees, capacity))
                counts[(int)sector]++;
        }

        return counts;
    }
}

internal sealed class CompanyMetrics
{
    public int Employees;
    public int Capacity;
    public long? Profit;
    public long? LastSamplePeriod;
    public string? SampleStatus;
    public long? LastSampleIncome;
    public long? LastSampleProfit;
    public List<long> Income = new();
    public List<ChartSample> Quotes = new();
    public List<TradeSample> Trades = new();

    private long lastCompactionDay = long.MinValue;

    public void Record(long period, int? price, long? income)
    {
        Quotes.Add(new ChartSample { period = period, price = price, income = income });
        long day = period / 48;
        if (day == lastCompactionDay) return;
        lastCompactionDay = day;
        long recentStart = (day - 7) * 48;
        long cutoff = period - 366 * 48;
        int write = 0;
        for (int read = 0; read < Quotes.Count; read++)
        {
            ChartSample sample = Quotes[read];
            if (sample.period < cutoff) continue;
            if (sample.period < recentStart && read + 1 < Quotes.Count && Quotes[read + 1].period / 48 == sample.period / 48)
                continue;
            Quotes[write++] = sample;
        }
        if (write < Quotes.Count) Quotes.RemoveRange(write, Quotes.Count - write);
    }
}

internal sealed class TradeSample
{
    public double period;
    public int price;
    public string kind = "";
    public bool closed;
}

internal sealed class ChartSample
{
    public long period;
    public int? price;
    public long? income;
}

