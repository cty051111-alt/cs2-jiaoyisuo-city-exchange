using System;
using Game.SceneFlow;

namespace Exchange.GameMod;

internal static class ExchangeText
{
    public static string Index => Translate("City composite · ECI", "全市综合指数 · ECI", "全市綜合指數 · ECI");
    public static string IndexDay => Translate("24 hours", "24 小时", "24 小時");
    public static string IndexMonth => Translate("30 days", "30 天", "30 天");
    public static string IndexTotal => Translate("Since launch", "累计", "累計");
    public static string Title => Translate("Exchange", "交易所", "交易所");
    public static string Treasury => Translate("City treasury", "市政金库", "市政金庫");
    public static string InvestmentCash => Translate("Investment cash", "投资账户余额", "投資帳戶餘額");
    public static string Buy => Translate("Buy", "买入", "買入");
    public static string SellAll => Translate("Sell all", "全部卖出", "全部賣出");
    public static string CompanyLabel => Translate("Company", "公司", "公司");
    public static string LegacyLabel => Translate("Legacy listing", "旧版股票", "舊版股票");
    public static string WithdrawAll => Translate("Withdraw all", "全部转出", "全部轉出");
    public static string SellPortfolio => Translate("Sell entire portfolio", "卖出全部持仓", "賣出全部持倉");
    public static string ConfirmPortfolio => Translate("Confirm sale of all holdings", "确认卖出全部持仓", "確認賣出全部持倉");
    public static string Sell => Translate("Sell", "卖出", "賣出");
    public static string Transfer => Translate("Transfer", "转账", "轉帳");
    public static string Portfolio => Translate("Portfolio", "持仓", "持倉");
    public static string TransactionHistory => Translate("Transaction history", "交易流水", "交易紀錄");
    public static string Deposit => Translate("Deposit", "转入", "轉入");
    public static string Withdraw => Translate("Withdraw", "转出", "轉出");
    public static string Market => Translate("Market", "市场", "市場");
    public static string NoHoldings => Translate("You have no holdings yet.", "你还没有持股。", "你還沒有持股。");
    public static string Income => Translate("Operating revenue", "营业收入", "營業收入");
    public static string Profit => Translate("Operating profit", "经营利润", "營運利潤");
    public static string Staffing => Translate("Employees / positions", "员工／岗位", "員工／職缺");
    public static string SellOnly => Translate("Sell only", "仅可卖出", "僅可賣出");
    public static string NoHistory => Translate("More samples are needed for a chart.", "数据积累后将显示曲线。", "資料累積後將顯示走勢。");
    public static string Back => Translate("Back to list", "返回列表", "返回清單");
    public static string MarketValue => Translate("Market value", "持仓市值", "持倉市值");
    public static object Chart => new
    {
        expand = Translate("Enlarge", "放大", "放大"),
        collapse = Translate("Collapse", "缩小", "縮小"),
        ranges = new[] { Translate("1 year", "1 年", "1 年"), Translate("90 days", "90 天", "90 天"),
            Translate("30 days", "30 天", "30 天"), Translate("7 days", "7 天", "7 天"),
            Translate("24 hours", "24 小时", "24 小時"), Translate("1 hour", "1 小时", "1 小時") },
        noHistory = NoHistory,
        archived = Translate("Archived quotes", "旧版报价记录", "舊版報價紀錄"),
        execution = Translate("Execution price", "成交价", "成交價"),
        estimate = Translate("Estimate", "估算", "估算"),
    };
    public static string LocationUnavailable => Translate("Company address unavailable", "暂无可定位的企业地址", "暫無可定位的企業地址");
    public static string AwaitingQuote => Translate("Awaiting next quote", "等待下一次报价", "等待下一次報價");
    public static string Locate => Translate("Locate company building", "定位公司建筑", "定位公司建築");
    public static string TransferFee => Translate("1% transfer fee", "转账手续费 1%", "轉帳手續費 1%");
    public static string Shares => Translate("Shares", "股数", "股數");
    public static string Amount => Translate("Amount", "金额", "金額");
    public static string Realized => Translate("Realized P/L", "已实现盈亏", "已實現損益");
    public static string AverageCost => Translate("Average cost", "持仓均价", "持倉均價");
    public static string Unrealized => Translate("Unrealized P/L", "浮动盈亏", "未實現損益");
    public static string Price => Translate("Price", "股价", "股價");
    public static string Empty => Translate("No companies listed in this sector yet.", "本板块暂无上市公司。", "本板塊暫無上市公司。");
    public static string StateOwned => Translate("State-owned", "国企", "國企");
    public static string ListingState => Translate("Status", "挂牌状态", "掛牌狀態");
    public static string MissingCompany => Translate("Company missing from the monthly survey.", "月度扫描未找到该企业。", "月度掃描未找到該企業。");
    public static string StaffingHalt => Translate("Staffing below listing requirements for two months.", "员工人数或岗位填充率连续两个月未达标。", "員工人數或職位填充率連續兩個月未達標。");
    public static string CurrentMonth => Translate("Exchange calendar month", "交易所当前月份", "交易所目前月份");
    public static string ListingProgress => Translate("Latest qualifying listing month", "最近达标的审核月份", "最近達標的審核月份");
    public static string LastQuote => Translate("Last valid quote", "最后有效报价", "最後有效報價");
    public static string FinancialSample => Translate("Last financial sample", "最近财务采样", "最近財務採樣");
    public static string SampleValid => Translate("Valid", "有效", "有效");
    public static string SampleLoss => Translate("Operating loss", "经营亏损", "經營虧損");
    public static string MonthlyAbsence => Translate("Company missing in three consecutive verified monthly surveys.", "连续三个月未在有效月度扫描中找到该企业。", "連續三個月未在有效月度掃描中找到該企業。");
    public static string EntityDeleted => Translate("Game confirmed entity deletion.", "游戏已确认企业实体删除。", "遊戲已確認企業實體刪除。");
    public static string SustainedLoss => Translate("Sustained losses and understaffing.", "持续亏损且用工不足。", "持續虧損且用工不足。");
    public static string MarketQuotesUnavailable => Translate("Market quotes temporarily unavailable. Orders are paused.", "行情暂不可用，下单已暂停。", "行情暫不可用，下單已暫停。");
    public static string QuoteUnavailable => Translate("Company or financial data unavailable this quote.", "本轮未取得企业或财务数据。", "本輪未取得企業或財務資料。");
    public static string Halted => Translate("Halted", "停牌", "停牌");
    public static string ListingReview => Translate("Awaiting two consecutive monthly records with revenue and profit.", "等待连续两个月的完整营收和利润数据。", "等待連續兩個月的完整營收和利潤資料。");
    public static string ReferencePrice => Translate("Reference price", "参考价", "參考價");
    public static string Unlimited => Translate("Trading requires a finite city treasury.", "交易需要使用关闭无限资金的城市。", "交易需要使用關閉無限資金的城市。");
    public static string InvalidAmount => Translate("Enter a valid amount.", "请输入有效金额或股数。", "請輸入有效金額或股數。");
    public static string OrderRejected => Translate("Check available cash, shares, and listing status.",
        "请检查可用资金、持股数量和上市状态。", "請檢查可用資金、持股數量和上市狀態。");

    public static string GetSector(Sector sector) => sector switch
    {
        Sector.Retail => Translate("Retail", "商业零售", "商業零售"),
        Sector.Manufacturing => Translate("Manufacturing", "工业制造", "工業製造"),
        Sector.Office => Translate("Office and technology", "办公科技", "辦公與科技"),
        Sector.Logistics => Translate("Transport and logistics", "物流运输", "運輸與物流"),
        _ => throw new ArgumentOutOfRangeException(nameof(sector)),
    };

    public static string GetStatus(ListingStatus status) => status switch
    {
        ListingStatus.Listed => Translate("Listed", "已上市", "已上市"),
        ListingStatus.DelistingReview => Translate("Delisting review", "退市观察", "退市觀察"),
        ListingStatus.ListingReview => Translate("Pending listing", "待上市", "待上市"),
        ListingStatus.Delisted => Translate("Delisted", "已退市", "已下市"),
        _ => Translate("Candidate", "待上市", "待上市"),
    };

    private static string Translate(string english, string simplified, string traditional) =>
        Select(GameManager.instance?.localizationManager.activeLocaleId, english, simplified, traditional);

    internal static string Select(string? locale, string english, string simplified, string traditional)
    {
        string[] parts = (locale ?? "").Replace('_', '-').Split('-');
        if (!parts[0].Equals("zh", StringComparison.OrdinalIgnoreCase))
            return english;

        foreach (string part in parts)
        {
            if (part.Equals("Hant", StringComparison.OrdinalIgnoreCase)) return traditional;
            if (part.Equals("Hans", StringComparison.OrdinalIgnoreCase)) return simplified;
        }

        foreach (string part in parts)
        {
            if (part.Equals("TW", StringComparison.OrdinalIgnoreCase)
                || part.Equals("HK", StringComparison.OrdinalIgnoreCase)
                || part.Equals("MO", StringComparison.OrdinalIgnoreCase))
                return traditional;
        }

        return simplified;
    }
}

