const React = window.React;
const { useEffect, useMemo, useRef, useState } = React;
const { bindValue, trigger, useValue } = window["cs2/api"];
const { Button, Panel } = window["cs2/ui"];

export const hasCSS = true;

const h = React.createElement;
const group = "exchange";
function useExchangeState() {
  const json = useValue(stateBinding);
  return useMemo(() => JSON.parse(json), [json]);
}
const stateBinding = bindValue(group, "state", "{}");
const historyBinding = bindValue(group, "history", "{}");
const openBinding = bindValue(group, "open", false);
const buildingListingBinding = bindValue(group, "buildingListing", "");
const requestedListingBinding = bindValue(group, "requestedListing", "");
const selectedEntityBinding = bindValue("selectedInfo", "selectedEntity", null);
const defaultZoom = 4;
const statusBinding = bindValue(group, "status", "");
const receiptBinding = bindValue(group, "tradeReceipt", 0);
const transferReceiptBinding = bindValue(group, "transferReceipt", 0);
const sectorIcons = ["Commercial", "ZoneIndustrialManufacturing", "ZoneOffice", "CargoTruck"];
const icon = (name, size = 22) => h("img", {
  src: "coui://ui-mods/exchange-icons/" + name + ".svg",
  width: size, height: size, className: "ex-icon", alt: ""
});
const button = (label, callback, disabled = false, symbol, kind = "", hint) =>
  h(Button, { onSelect: callback, disabled, variant: "flat", className: "ex-button " + kind, tooltipLabel: hint, "aria-label": hint },
    h("span", { className: "ex-button-content" }, symbol && icon(symbol), label));
const amount = input => /^\d+$/.test(input) && Number(input) <= 2147483647 ? Number(input) : 0;
const money = value => Number(value || 0).toFixed(2);

function StockTicker({ text }) {
  const viewport = useRef(null);
  const label = useRef(null);
  const [duration, setDuration] = useState(0);
  useEffect(() => {
    const measure = () => {
      if (!viewport.current || !label.current) return;
      const available = viewport.current.getBoundingClientRect().width;
      const width = label.current.getBoundingClientRect().width;
      setDuration(available > 0 && width > available + 1 ? (width + 28) / 42 : 0);
    };
    measure();
    window.addEventListener("resize", measure);
    const observer = typeof window.ResizeObserver === "function" ? new window.ResizeObserver(measure) : null;
    if (observer) {
      observer.observe(viewport.current);
      observer.observe(label.current);
    }
    return () => {
      window.removeEventListener("resize", measure);
      if (observer) observer.disconnect();
    };
  }, [text]);
  return h("span", { className: "ex-ticker-window", ref: viewport },
    h("span", { className: duration ? "ex-ticker-track ex-ticker-moving" : "ex-ticker-track",
      style: duration ? { animationDuration: duration + "s" } : undefined },
      h("span", { className: "ex-ticker-copy", ref: label }, text),
      duration > 0 && h("span", { className: "ex-ticker-copy", "aria-hidden": true }, text)));
}

function monthLabel(month) {
  return month == null ? "—" : Math.floor(month / 12) + "-" + String(month % 12 + 1).padStart(2, "0");
}

function quoteTime(period) {
  const date = new Date(period * 1800000 - 62135596800000);
  return date.toISOString().slice(0, 16).replace("T", " ");
}

function PriceChart({ history, label, series, zoom, setZoom, controls, quotePeriod }) {
  const [hover, setHover] = useState(null);
  const hours = [366 * 24, 90 * 24, 30 * 24, 7 * 24, 24, 1][zoom];
  const samples = history.quotes || [];
  const trades = series === "price" ? history.trades || [] : [];
  const last = Math.max(quotePeriod || 0, samples.length ? samples[samples.length - 1].period : 0,
    trades.length ? trades[trades.length - 1].period : 0);
  const legacy = series === "price" && !samples.length && !trades.length && (history.prices || []).length > 0;
  const start = legacy ? 1 : last - hours * 2;
  const end = legacy ? history.prices.length : last;
  const points = legacy ? history.prices.map((price, i) => ({ period: i + 1, price }))
    : samples.filter(s => s.period >= start && Number.isFinite(s[series]));
  const timeLabel = period => legacy ? "#" + Math.round(period) : quoteTime(period);
  const values = points.map(s => s[series]);
  const markers = trades.filter(trade => trade.period >= start && trade.period <= end);
  const scaleValues = values;
  let min = scaleValues[0] ?? 0;
  let max = min;
  for (const value of scaleValues) {
    min = Math.min(min, value);
    max = Math.max(max, value);
  }
  const pad = Math.max(series === "price" ? 2 : 1, (max - min) * 0.08);
  const y = value => 105 - (value - min + pad) * 100 / (max - min + 2 * pad);
  const span = end - start;
  const chartX = period => span ? 8 + (period - start) * 544 / span : 280;
  const xs = points.map(point => chartX(point.period));
  const colors = { up: "#f07579", down: "#58ca9b", flat: "#a6b2bb", income: "#b6a4ee" };
  const direction = i => series !== "price" ? "income" : i === 0 || values[i] === values[i - 1]
    ? "flat" : values[i] > values[i - 1] ? "up" : "down";
  const markerPositions = values.length ? markers.map(trade => {
    const x = Math.max(xs[0], Math.min(xs[xs.length - 1], chartX(trade.period)));
    const right = xs.findIndex(point => point >= x);
    const value = right < 0 ? values[values.length - 1] : right === 0 ? values[0]
      : values[right - 1] + (values[right] - values[right - 1]) *
        (x - xs[right - 1]) / (xs[right] - xs[right - 1]);
    return { trade, x, value };
  }) : [];
  const hoveredTrade = hover == null ? null : markerPositions.slice().reverse()
    .find(marker => Math.abs(marker.x - hover) <= 6);
  const paths = {};
  for (let i = 1; i < values.length; i++) {
    const key = direction(i);
    paths[key] = (paths[key] || "") + "M" + xs[i - 1] + " " + y(values[i - 1])
      + "L" + xs[i] + " " + y(values[i]);
  }
  const latestColor = colors[direction(values.length - 1)];
  const formatValue = series === "price" ? value => String(Math.round(value)) : money;
  const active = hover == null || !points.length ? null : (() => {
    const x = Math.max(xs[0], Math.min(xs[xs.length - 1], hover));
    const right = xs.findIndex(point => point >= x);
    if (right <= 0 || Math.abs(xs[right] - x) < 3)
      return { x: xs[right], period: points[right].period, value: values[right], estimate: false };
    const left = right - 1;
    if (x - xs[left] < 3)
      return { x: xs[left], period: points[left].period, value: values[left], estimate: false };
    const fraction = (x - xs[left]) / (xs[right] - xs[left]);
    return { x, period: points[left].period + fraction * (points[right].period - points[left].period),
      value: values[left] + fraction * (values[right] - values[left]), estimate: true };
  })();
  const changeZoom = next => { setHover(null); setZoom(next); };
  const move = event => {
    const box = event.currentTarget.getBoundingClientRect();
    const x = (event.clientX - box.left) * 560 / Math.max(1, box.width);
    setHover(x);
  };
  const grid = [0, 1, 2, 3, 4];
  const tradeColors = { buy: "#ffffff", gain: "#f07579", loss: "#58ca9b", flat: "#a6b2bb" };
  return h("div", { className: "ex-chart" },
    h("div", { className: "ex-legend" }, h("span", { style: { backgroundColor: latestColor } }), label),
    !legacy && h("div", { className: "ex-scale" },
      button("−", () => changeZoom(zoom - 1), zoom === 0, null, "ex-zoom", controls.collapse),
      h("span", null, controls.ranges[zoom]),
      button("+", () => changeZoom(zoom + 1), zoom === controls.ranges.length - 1, null, "ex-zoom", controls.expand)),
    h("div", { className: "ex-chart-readout" }, hoveredTrade ? timeLabel(hoveredTrade.trade.period) + " · " + controls.execution + " " + hoveredTrade.trade.price : active
      ? timeLabel(active.period) + "  ·  " + label + " " + formatValue(active.value)
        + (active.estimate ? " (" + controls.estimate + ")" : "")
      : values.length ? (legacy ? controls.archived + " · " : "") + label + "  " + formatValue(values[values.length - 1]) : controls.noHistory),
    scaleValues.length > 0 && h("div", { className: "ex-chart-body" },
      h("div", { className: "ex-chart-axis" }, grid.map(i =>
        h("span", { key: i }, formatValue(max + pad - (max - min + 2 * pad) * i / 4)))),
      h("div", { className: "ex-chart-plot", onMouseMove: move, onMouseLeave: () => setHover(null) },
        h("svg", { width: "100%", height: 122, viewBox: "0 0 560 110", preserveAspectRatio: "none", "aria-label": label },
          grid.map(i => h("line", { key: "y" + i, x1: 0, x2: 560, y1: 5 + 25 * i, y2: 5 + 25 * i, stroke: "#718086", opacity: 0.48 })),
          grid.map(i => h("line", { key: "x" + i, x1: 8 + i * 136, x2: 8 + i * 136, y1: 5, y2: 105, stroke: "#718086", opacity: 0.48 })),
          Object.entries(paths).map(([key, d]) =>
            h("path", { key, d, fill: "none", stroke: colors[key], strokeWidth: 2, strokeLinecap: "round" })),
          values.length > 0 && h("circle", { cx: xs[xs.length - 1], cy: y(values[values.length - 1]), r: 3, fill: latestColor }),
          markerPositions.map(({ trade, x, value }, index) => h("circle", { key: index, cx: x, cy: y(value),
            r: 6, fill: tradeColors[trade.kind], stroke: "#1d2930", strokeWidth: 1.5 })),
          active && h("line", { x1: active.x, x2: active.x, y1: 0, y2: 110, stroke: "#adc4d0", strokeDasharray: "3 4" }),
          active && !hoveredTrade && h("circle", { cx: active.x, cy: y(active.value), r: 4, fill: "#edf9ff" })))),
    scaleValues.length > 0 && h("div", { className: "ex-chart-range" },
      h("span", null, timeLabel(start)), h("span", null, span ? timeLabel(end) : "")));
}

function ExchangeLauncher() {
  const isOpen = useValue(openBinding);
  const state = useExchangeState();
  const title = state.title || "Exchange";
  return h(Button, { onSelect: () => trigger(group, "setOpen", !isOpen), variant: "flat",
    className: "ex-button ex-launcher", tooltipLabel: title, "aria-label": title },
    h("span", { className: "ex-launcher-content" }, icon("Economy", 24), h("span", null, title)));
}

function BuildingListingShortcut() {
  const selected = useValue(selectedEntityBinding);
  const listing = useValue(buildingListingBinding);
  const state = useExchangeState();
  const index = selected?.index || 0;
  const version = selected?.version || 0;
  const title = state.title || "Exchange";

  useEffect(() => {
    trigger(group, "inspectBuilding", index, version);
  }, [index, version]);

  useEffect(() => {
    if (!index || !listing.startsWith(index + ":" + version + ":")) return;

    const badge = document.createElement("button");
    badge.type = "button";
    badge.className = "ex-building-listing";
    badge.title = title;
    badge.setAttribute("aria-label", title);
    const glyph = document.createElement("img");
    glyph.src = "coui://ui-mods/exchange-icons/Economy.svg";
    glyph.alt = "";
    badge.appendChild(glyph);
    badge.addEventListener("click", event => {
      event.stopPropagation();
      trigger(group, "openBuildingListing");
    });

    const attach = () => {
      const header = document.querySelector('[class*="selected-info-panel_"] [class*="title-section_"]');
      const tabs = header?.querySelector('[class*="tab-bar_"]');
      const palette = tabs?.querySelector('[src*="Palette_Button.svg"]');
      const reference = palette?.closest('button,[role="tab"],[role="button"]') ||
        (tabs && Array.from(tabs.children).filter(child => child !== badge).pop());
      const target = tabs || header;
      if (!target) return;
      if (reference) {
        const size = reference.getBoundingClientRect();
        const iconSize = palette?.getBoundingClientRect();
        if (size.width > 0 && size.height > 0) {
          badge.style.width = size.width + "px";
          badge.style.height = size.height + "px";
        }
        if (iconSize?.width > 0) {
          glyph.style.width = iconSize.width + "px";
          glyph.style.height = iconSize.height + "px";
        }
      }
      if (badge.parentNode !== target) target.appendChild(badge);
    };
    attach();
    const observer = typeof window.MutationObserver === "function" ? new window.MutationObserver(attach) : null;
    if (observer) observer.observe(document.body, { childList: true, subtree: true });
    const timer = observer ? null : window.setInterval(attach, 300);
    return () => {
      if (observer) observer.disconnect();
      if (timer != null) window.clearInterval(timer);
      if (badge.parentNode) badge.parentNode.removeChild(badge);
    };
  }, [index, version, listing, title]);
  return null;
}

function ExchangePanel() {
  const historyJson = useValue(historyBinding);
  const history = useMemo(() => JSON.parse(historyJson), [historyJson]);
  const isOpen = useValue(openBinding);
  const state = useExchangeState();
  const status = useValue(statusBinding);
  const requestedListing = useValue(requestedListingBinding);
  const receipt = useValue(receiptBinding);
  const transferReceipt = useValue(transferReceiptBinding);
  const [portfolio, setPortfolio] = useState(false);
  const [confirmPortfolio, setConfirmPortfolio] = useState(false);
  const [indexSlot, setIndexSlot] = useState(null);
  const [sector, setSector] = useState(0);
  const [transfer, setTransfer] = useState("");
  const [shares, setShares] = useState("1");
  const [companyId, setCompanyId] = useState("");
  const [page, setPage] = useState(0);
  const [series, setSeries] = useState("price");
  const [zoom, setZoom] = useState(defaultZoom);
  useEffect(() => {
    setSeries("price");
    setZoom(defaultZoom);
    if (isOpen) trigger(group, "selectCompany", indexSlot == null ? companyId : "index:" + indexSlot);
  }, [companyId, indexSlot, isOpen]);
  useEffect(() => {
    if (!isOpen || !requestedListing) return;
    setIndexSlot(null);
    setCompanyId(requestedListing);
    const listing = state.companies?.find(company => company.id === requestedListing);
    if (listing) setSector(listing.sector);
    setPortfolio(false);
    setPage(0);
    setConfirmPortfolio(false);
    setShares("1");
    setSeries("price");
    setZoom(defaultZoom);
    trigger(group, "acknowledgeListing");
  }, [isOpen, requestedListing]);
  useEffect(() => { setShares("1"); setConfirmPortfolio(false); }, [receipt]);
  useEffect(() => { setTransfer(""); }, [transferReceipt]);
  if (!isOpen || !state.labels) return null;

  const label = state.labels;
  const quoteRank = company => !company.tradable ? 2 : company.change ? 0 : 1;
  const rows = state.companies
    .filter(company => portfolio ? company.shares > 0 : company.marketVisible && company.sector === sector)
    .sort((a, b) => quoteRank(a) - quoteRank(b)
      || (a.listedMonth ?? Infinity) - (b.listedMonth ?? Infinity));
  const lastPage = Math.max(0, Math.ceil(rows.length / 4) - 1);
  const currentPage = Math.min(page, lastPage);
  const movePage = direction => setPage(Math.max(0, Math.min(lastPage, currentPage + direction)));
  const selected = state.companies.find(company => company.id === companyId);
  const enterListing = company => { setSector(company.sector); setCompanyId(company.id); };
  const transferAmount = amount(transfer);
  const shareCount = amount(shares);
  const fee = Math.ceil(transferAmount / 100);
  const blocked = state.unlimited;
  const ordersBlocked = blocked || state.quotesUnavailable;
  const showPortfolio = value => { setPortfolio(value); setCompanyId(""); setPage(0); setConfirmPortfolio(false); };
  const field = (title, value, update) => h("label", { className: "ex-field" }, h("span", null, title),
    h("input", { className: "ex-input", value, onChange: event => update(event.target.value) }));
  const line = (title, value) => h("div", { className: "ex-line" }, h("span", null, title), h("strong", null, value));
  const indices = state.indices || [];
  const percentNumber = value => Number(value.toFixed(Math.abs(value) < 0.01 ? 4 : 2)) + "%";
  const formatPercent = value => value == null ? "—" :
    (value > 0 ? "▲ +" : value < 0 ? "▼ " : "") + percentNumber(value);
  const indexNames = [label.index, ...state.sectors];
  const indexContent = () => {
    const current = indices[indexSlot];
    const indexId = "index:" + indexSlot;
    return h(React.Fragment, null,
      button(label.back, () => setIndexSlot(null), false, "Back"),
      h("div", { className: "ex-index-grid" }, indices.map((item, index) => h("div", { key: index },
        button(h("span", { className: "ex-index-cell" },
          h("span", { className: "ex-index-title" }, icon(index === 0 ? "Economy" : sectorIcons[index - 1], 18), indexNames[index]),
          h("strong", null, item.count ? money(item.level) : "—"),
          h("span", null, formatPercent(item.day))), () => setIndexSlot(index), false,
          null, indexSlot === index ? "ex-active" : "")))),
      line(label.indexDay, formatPercent(current.count ? current.day : null)),
      line(label.indexMonth, formatPercent(current.count ? current.month : null)),
      line(label.indexTotal, formatPercent(current.count ? current.total : null)),
      h(PriceChart, { key: indexId, history: history.id === indexId ? history : {}, label: indexNames[indexSlot],
        series: "price", zoom, setZoom, controls: label.chart, quotePeriod: state.quotePeriod }));
  };
  return h(Panel, { header: state.title, draggable: true, onClose: () => trigger(group, "setOpen", false),
    initialPosition: { x: 0.22, y: 0.15 } },
  h("div", { className: "ex-shell" },
    state.quotesUnavailable && h("div", { className: "ex-review", role: "status" }, label.quotesUnavailable),
    indexSlot != null && indices[indexSlot] ? indexContent() : h(React.Fragment, null,
    !selected && h(React.Fragment, null,
    h("div", { className: "ex-wallets" },
      [[label.treasury, state.treasury, "Money"], [label.cash, state.cash, "Economy"],
        [label.realized, state.realized, "CompanyProfit"]].map(([title, value, glyph]) =>
        h("div", { key: glyph, className: "ex-wallet" },
          h("div", { className: "ex-wallet-label" }, icon(glyph, 24), title),
          h("strong", null, money(value))))),
    blocked && h("div", null, label.unlimited),
    h("div", { className: "ex-transfer" },
      field(label.amount, transfer, setTransfer),
      button(label.deposit, () => trigger(group, "deposit", transferAmount),
        blocked || transferAmount < 100 || transferAmount > state.treasury, "Deposit", "ex-primary"),
      button(label.withdraw, () => trigger(group, "withdraw", transferAmount),
        blocked || transferAmount < 100 || transferAmount > state.cash, "Withdraw"),
      button(label.withdrawAll, () => trigger(group, "withdrawAll"),
        blocked || state.cash <= 1, "Withdraw")),
    line(label.fee, transferAmount >= 100 ? money(fee) : ""),
    h("div", { className: "ex-tabs ex-primary-tabs" },
      button(label.market, () => showPortfolio(false), false, "Economy", !portfolio ? "ex-active" : ""),
      button(label.portfolio, () => showPortfolio(true), false, "Company", portfolio ? "ex-active" : "")),
    !portfolio && !selected && indices.length > 0 && h("div", { className: "ex-index-home" },
      button(h("span", { className: "ex-index-summary" }, label.index,
        h("strong", null, indices[0].count ? money(indices[0].level) : "—"),
        h("span", null, label.indexDay + "  " + formatPercent(indices[0].day))),
      () => setIndexSlot(0), false, "Economy")),
    !portfolio && !selected && h("div", { className: "ex-tabs" },
      state.sectors.map((name, index) => h("div", { key: name },
        button(name, () => { setSector(index); setPage(0); }, false, sectorIcons[index], sector === index ? "ex-active" : "")))),
    !selected && h("div", { className: "ex-list", key: portfolio ? "holdings" : "sector-" + sector, tabIndex: 0,
      onWheel: event => { if (lastPage && event.deltaY) { event.stopPropagation(); movePage(Math.sign(event.deltaY)); } } },
      rows.length === 0 && h("div", { className: "ex-empty" }, icon(sectorIcons[sector], 36), portfolio ? label.noHoldings : label.empty),
      rows.slice(currentPage * 4, currentPage * 4 + 4).map(company => h("div", { key: company.id },
        button(h(React.Fragment, null, company.stateOwned && h("span", { className: "ex-state-owned" }, label.stateOwned), h(StockTicker, { text: company.name + "  ·  " + (company.price == null ? "—" : String(company.price)) +
          (company.change === 0 ? "  0%" : company.change ? "  " + (company.change > 0 ? "▲ +" : "▼ ") + percentNumber(company.change) : "") + "  ·  " +
          (portfolio ? label.shares + " " + company.shares : company.awaitingQuote ? label.awaitingQuote : company.status) })),
          () => enterListing(company), false, "Company",
          company.change > 0 ? "ex-quote-up" : company.change < 0 ? "ex-quote-down" : ""))))),
    !selected && lastPage > 0 && h("div", { className: "ex-scale" },
      button("◀", () => movePage(-1), currentPage === 0, null, "ex-zoom"),
      h("span", null, (currentPage + 1) + " / " + (lastPage + 1)),
      button("▶", () => movePage(1), currentPage === lastPage, null, "ex-zoom")),
    portfolio && !selected && rows.length > 0 && h("div", { className: "ex-portfolio-actions" },
      button(confirmPortfolio ? label.confirmPortfolio : label.sellPortfolio,
        () => confirmPortfolio ? trigger(group, "sellPortfolio") : setConfirmPortfolio(true),
        ordersBlocked || !rows.some(company => company.sellable), "Trade"),
      confirmPortfolio && button(label.back, () => setConfirmPortfolio(false), false, "Back")),
    selected && h("div", { className: "ex-detail" },
      button(label.back, () => setCompanyId(""), false, "Back"),
      h("div", { className: "ex-company-header" },
        button(selected.name, () => trigger(group, "locateCompany", selected.id), !state.canLocate, "Company", "", state.canLocate ? label.locate : label.locationUnavailable),
        h("span", { className: "ex-industry" }, icon(sectorIcons[selected.sector], 18),
          state.sectors[selected.sector] + (state.selectedDistrict ? " · " + state.selectedDistrict : ""))),
      h("div", { className: "ex-company-meta" },
        line(selected.review ? label.referencePrice : label.price, selected.price == null ? "—" : String(selected.price)),
        line(label.shares, selected.shares),
        line(label.unrealized, selected.price == null ? "—" : money((selected.price - selected.averageCost) * selected.shares))),
      line(label.listingState, selected.stateOwned ? selected.status + " · " + label.stateOwned : selected.status),
      !state.canLocate && h("div", { className: "ex-review" }, label.locationUnavailable),
      selected.awaitingQuote && h("div", { className: "ex-review" }, label.awaitingQuote),
      selected.review && h("div", { className: "ex-review" }, selected.haltReason || label.review),
      (selected.retirementReason === "entityDeleted" || selected.retirementReason === "confirmedMonthlyAbsence") && h("div", { className: "ex-review" }, selected.retirementReason === "entityDeleted" ? label.entityDeleted : label.monthlyAbsence),
      selected.retirementReason === "sustainedLossAndUnderstaffing" && h("div", { className: "ex-review" }, label.sustainedLoss),
      selected.pendingListing && line(label.currentMonth, monthLabel(state.calendarMonth)),
      selected.pendingListing && line(label.listingProgress, monthLabel(selected.lastCompleteListingMonth)),
      line(label.lastQuote, selected.lastQuotePeriod == null ? "—" : quoteTime(selected.lastQuotePeriod)),
      line(label.financialSample, selected.lastSample == null ? "—" : quoteTime(selected.lastSample) + " · " +
        (selected.sampleStatus === "loss" ? label.sampleLoss : selected.sampleStatus === "valid" ? label.sampleValid : label.sampleMissing)),
      selected.sampleIncome != null && line(label.income, money(selected.sampleIncome)),
      selected.sampleProfit != null && line(label.profit, money(selected.sampleProfit)),
      h("div", { className: "ex-transfer" }, field(label.shares, shares, setShares),
        button(label.buy, () => trigger(group, "buy", selected.id, shareCount),
          ordersBlocked || selected.sellOnly || !selected.tradable || !shareCount || shareCount * selected.price > state.cash, "Economy", "ex-primary"),
        button(label.sell, () => trigger(group, "sell", selected.id, shareCount),
          ordersBlocked || !selected.sellable || !shareCount || shareCount > selected.shares, "Trade"),
        button(label.sellAll, () => trigger(group, "sellAll", selected.id),
          ordersBlocked || !selected.sellable || selected.shares <= 0, "Trade")),
      h("div", { className: "ex-tabs ex-primary-tabs" },
        button(label.price, () => setSeries("price"), false, "Economy", series === "price" ? "ex-active" : ""),
        button(label.income, () => setSeries("income"), false, "CompanyProfit", series === "income" ? "ex-active" : "")),
      h(PriceChart, { key: selected.id + series, history: history.id === selected.id ? history : {}, series, zoom, setZoom,
        label: series === "price" ? label.price : label.income, controls: label.chart, quotePeriod: state.quotePeriod }),
      h("div", { className: "ex-company-meta" },
        line(label.profit, selected.profit == null ? "—" : money(selected.profit)),
        line(label.staffing, selected.employees == null ? "—" : selected.employees + " / " + selected.capacity),
        line(label.cost, money(selected.averageCost)))),
    status && h("div", { role: "status" }, status))));
}

export default function register(registry) {
  registry.append("GameTopLeft", ExchangeLauncher);
  registry.append("Game", BuildingListingShortcut);
  registry.append("Game", ExchangePanel);
}





