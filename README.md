# CS2 City Exchange · 都市：天际线 II 城市交易所

《都市：天际线 II》的城市股票交易模组。支持中文和英文界面。

**[下载 Windows 双语安装包](downloads/Exchange-Windows-Installer-Bilingual.zip?raw=true)**

## 中文

用市政资金向投资账户转账，交易城市企业的股票。市场分为商业零售、工业制造、办公科技和物流运输四个板块，提供持仓、股价、营收与成交图表，以及城市和板块指数。账户与持仓随城市存档保存。

1. 完全退出游戏，解压整个 ZIP。
2. 双击 `Install-Exchange.cmd` 安装或覆盖更新。压缩包内有中英文使用、排障和卸载说明。
3. 启动游戏并加载城市，从左上角打开「交易所」。买卖需要关闭「无限资金」。新城市需要时间积累上市公司和行情。

这是 Windows 测试版，构建时引用游戏 1.6.2f1 的程序集。游戏更新或与其他模组同时使用时，建议先用存档副本测试。

## English

Exchange adds a city stock market to Cities: Skylines II. Transfer city funds to an investment account and trade shares in local companies across retail, manufacturing, office and technology, and logistics. Track holdings, prices, revenue, transaction markers, and citywide and sector indices. Your investment account and holdings are stored with your city save.

1. Exit the game and extract the entire ZIP.
2. Double-click `Install-Exchange.cmd` to install or update the mod. The archive includes a bilingual guide with troubleshooting and uninstall instructions.
3. Start the game, load a city, and open **Exchange** in the upper-left corner. Trading requires Unlimited Money to be disabled. Listings and chart history build up as the city runs.

This is a Windows beta built against game version 1.6.2f1. Test on a copy of your save after game updates or when combining the mod with others.

## 源码 / Source

- `exchange/GameMod/` — 游戏集成与报价 / Game integration and quotes
- `exchange/Market.cs` and `exchange/Ledger.cs` — 上市、交易及记账 / Listings, trades, and ledger
- `exchange/UI/` — 界面与资源 / UI and assets
- `exchange/Exchange.Core.csproj` — 可独立编译的核心项目 / Standalone core project. The full game mod also requires assemblies from a local game installation.
