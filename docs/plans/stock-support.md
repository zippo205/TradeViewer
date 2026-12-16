# Implementation Plan: Stocks and ETFs

## Status

```text
Epic:     Stocks and ETFs (P1 - Workstation)
Status:   In work; plan, proposals and Q1/Q2 approved by the owner 2026-12-16
Branch:   feature/stock-support
Next:     step 7: the owner's look; then approval, Pi with the owner's go-ahead
Baseline: docs as of commit abdd122 (main)
```

Update this section whenever a step is completed.

---

# Why This Epic Comes Now

- The Downloader provides US and Xetra stocks and ETFs through `tradingview` since 2026-12-16
  (deployed on home8).
- The owner wants it before the Test-Run Viewer, which still waits for EWTS's test-run files.
- It needs Symbol Catalog and Downloader Monitoring, both done.

---

# Knowledge Sources

```text
docs/specification.md
    -> AS2 (picker with exchange and currency, no fixed list), AS3 (no 4h subscribed), AS6 (currency,
       daily change by trading day), MD2 (checks along the session), MD3 (no 4h), MD7 (UTC),
       MD8 (current 1d/1w candle without volume), MD9 (1d/1w from their files), CH1 (title line),
       SC22 (no scenario tool on stocks)
docs/architecture.md
    -> 5 (SymbolInfo, Session, TimeframeAggregator, CandleFileRules), 6 (flow, sync, serving
       candles, without the Downloader), 7 (copied contracts), 9 (/api/candles), 10 (chart module)
docs/decisions/0008, 0009, 0015, 0016
docs/knowledge/downloader-interface.md
    -> Output Layout, symbols.json, Header Format, TradingView, Symbol Catalog, Lookup
```

---

# Scope

In scope:

- Reading the header format (`tradingview`); a file reader chosen by the source.
- Exchange sessions in their time zones with summer time: the trading day, the periods of 1h
  and 1d/1w candles of a session, the session windows of the sync.
- The currency (and the exchange, from the catalog) stored with the asset and shown in the
  picker, the watchlist row and the chart's title line.
- `tradingview` offered in the picker; no fixed list for it.
- No 4h for assets with exchange hours: not subscribed, not served, button disabled.
- The current candle along the session; 1d and 1w without volume.
- The daily change of a watchlist row by trading day.
- The sync of an asset with exchange hours only in its session windows.
- No scenario tool on a stock chart.

Not in scope:

- `yahoo` and Forex (session `newYorkClose`), building timeframes a source lacks (MD3 for Forex).
- Scenarios of stocks (decision 0016).
- Holidays and early closes: the Downloader does not list them (see P4).
- Gaps inside stock files: the Downloader does not report them yet.

---

# Design

## Domain

```text
Assets/Session         + methods of an exchange session, with TimeZoneInfo (IANA ids; summer time):
                         TradingDay(time) -> the trading date a time belongs to
                         OpenAt(date), CloseAt(date) -> UTC instants of that day
                         HasExchangeHours (Type == Exchange)
Assets/SymbolInfo      + Currency (string?, e.g. USD, EUR), Exchange (string?, from the catalog)
Assets/AssetTimeframes which timeframes an asset has: the source's, without 4h for exchange
                         hours (decisions 0008, 0015); used when adding (AS3) and serving (MD3)
MarketData/SessionPeriods
                       the period a candle of a timeframe belongs to, along the session:
                         continuous: Timeframes.OpenTime as today
                         exchange 15m/1h: from the session open in steps of the timeframe, the
                           last one cut at the close (US 1h 15:30-16:00)
                         exchange 1d: 00:00 UTC of the trading date; 1w: the Monday of it
MarketData/TimeframeAggregator
                       CurrentCandle takes the session: the period from SessionPeriods; for
                         exchange hours 1d is built from the smallest timeframe, without volume,
                         and 1w from the closed 1d candles of the week plus the current 1d (P1)
Assets/RowFigures      + Of for exchange hours: previous close = the newest 1d candle before
                         the trading date of the last close; the last close is the day's 1d
                         close once that candle exists (P2)
```

`Candle.Volume` stays `double`; "no volume" of the current candle is a flag on the page
(`CandleSeriesPage.CurrentWithoutVolume`), not a NaN in the domain; the endpoint writes it as
null (P3).

## Infrastructure

```text
MarketData/Files/HeaderCandleFileReader
                       timestamp,open,high,low,close,volume with a header row; optional columns
                       by name ignored; an empty value in a required column is invalid; rows
                       checked with CandleFileRules as today
MarketData/Files/CandleFileReaders
                       the reader per source: binance -> Binance format, tradingview -> header
                       format; an unknown source is an import error, not a crash
MarketData/Downloader/Contracts
                       copied again from Downloader.Contracts (currency in catalog and lookup)
MarketData/Sync/SyncSchedule
                       due times of an asset: continuous as today; exchange hours only from the
                       session open until 45 minutes after the close (the day is over after 30
                       minutes, the Downloader's next cycle follows), Monday to Friday local
Workspace script 0008  assets.currency, assets.exchange (NULL for every existing asset)
```

## Application and Api

- Assets: `SymbolSources.Chartable` = binance, tradingview. The catalog search passes exchange
  and currency through; adding takes the exchange from the picked catalog entry and the currency
  from the lookup. A tradingview asset without the Downloader: "Stocks and ETFs are added while
  the Downloader is reachable."
- Subscriptions and AS7 send only the asset's timeframes (`AssetTimeframes`).
- `/api/candles`: 4h of an exchange asset is 422; the current candle along the session; for
  1d/1w of exchange hours its volume is null in the `v` column (P3).
- Watchlist rows and asset responses carry currency and exchange.

## Chart module and Web

- Chart module: the last element's volume can be missing: no volume bar for it.
- Watchlist row: last close with currency. Chart title line: name, source, exchange, currency.
- Picker: source choice binance | tradingview; each hit shows exchange and currency.
- Timeframe buttons: 4h disabled for exchange assets (from the asset's timeframes).
- Tool rail: "scenario from a range" not shown for an asset with exchange hours (SC22).

---

# Steps

```text
1  Data for development and tests: a few tradingview symbols on the Pi's Downloader under a dev
   client (question Q1), their folders synced into the frozen copy ~/marketdata; small real files
   copied into tests/fixtures/marketdata/tradingview (US and Xetra, 15m/1h/1d/1w, a summer time
   change). The old TEAM and TSLA folders of the frozen copy stay unused.
2  Domain: Session methods, SessionPeriods, AssetTimeframes, TimeframeAggregator along the
   session, RowFigures by trading day. Unit tests with New York and Berlin across the summer time
   changes (2026-03-08 US, 2026-03-29 EU: the weeks the offset differs), the 30-minute bars, the
   Xetra 17:00 4h bar never asked for, weekly from daily.
3  Header format reader and readers per source; import of a tradingview asset from the frozen
   copy and from fixtures; MD6 for broken header files. Integration tests.
4  Contracts copied again, script 0008 (currency, exchange), SymbolInfo, lookup and catalog
   mapping; the Downloader client tested with recorded answers of the Pi's catalog (SAP, BRK-B).
5  Assets and Api: tradingview chartable, add flow with exchange and currency, subscriptions
   without 4h, /api/candles (422 for 4h, current candle, no volume), watchlist figures, sync
   schedule along the session. Handler and endpoint tests.
6  Web and chart module: picker, row, title line, timeframe buttons, no volume bar for the
   current 1d/1w candle, no scenario tool. Vitest; browser check: add XETR:SAP and NASDAQ:AAPL
   (against a fake Downloader on WSL serving recorded answers), chart all timeframes, 4h
   disabled, the current daily candle without volume.
7  Finish: a dev run against the Pi's Downloader with the dev client (adds, imports, syncs a
   session), Docker (time zone data in the image), NF1 with a stock, README, runbook,
   architecture (5, 6, 9, 10), knowledge; the owner's look. Pi only with the owner's go-ahead.
```

---

# Proposals

```text
P1  The current weekly candle of a stock is built from the closed 1d candles of the week plus
    the current 1d candle, not from 15m: the days already over then carry the official values
    (closing auction), only today is built.
P2  Once the 1d candle of a trading day exists, the watchlist row shows its close (with the
    closing auction) as the last close, at the time of the session close; before that the close
    of the newest 15m candle.
P3  "No volume" travels as null in the `v` column of the last element; the chart module draws
    no volume bar for null. No separate flag in the response.
P4  Holidays and early closes are not known (the Downloader does not list them): on a holiday
    the sync still checks during the session window and finds nothing, which costs a few
    requests. MD2 said "not on holidays"; corrected to "not at night or at weekends" (done).
P5  The exchange of an asset is taken from the catalog entry the user picked (the lookup has no
    exchange). An asset added without the catalog has none; the title line then leaves it out.
P6  A day with a missing session (holiday) or a short day needs no special code: candles that
    are not there are not drawn, and the next trading day follows directly on the axis.
```

---

# Questions for the Owner

```text
Q1  Development data: may the agent subscribe five symbols on the Pi's Downloader under the client
    `tradeviewer-dev` (XETR:SAP, NASDAQ:AAPL, NYSE:BRK.B, AMEX:SPY and a Xetra ETF, history one
    year on 15m and 1h, complete on 1d and 1w), copy their folders into the frozen copy
    ~/marketdata (read only on the Pi), and end the subscriptions when the epic is done?
    Recommended: yes. Without it there are no current tradingview files to develop against.
Q2  Small real files (a few days of SAP and AAPL per timeframe, some kB) as test fixtures in the
    repository? Recommended: yes; tests never read ~/marketdata.
```

---

# Result of Step 2 (2026-12-16)

```text
Domain     MarketData/CandlePeriods (Continuous; Exchange with TimeZoneInfo: trading date, open
           time per timeframe counted from the session open in the offset of its day, last
           intraday candle cut at the close, 1d/1w labels at 00:00 UTC); Session.HasExchangeHours,
           Session.Periods; Assets/AssetTimeframes (no 4h with exchange hours);
           TimeframeAggregator.CurrentCandle with periods (weekly from daily labels uses the UTC
           rule, P1); RowFigures.Of with periods (previous trading day, P2).
Tests      CandlePeriodsTests (New York and Berlin across the 2026 summer time changes, the
           30-minute bars, labels), aggregator and row figure cases for stocks; 38 in the
           three classes.
Step 1     five symbols subscribed under tradeviewer-dev on the Pi (XETR:SAP, NASDAQ:AAPL,
           NYSE:BRK.B, AMEX:SPY, XETR:EUNL; 15m/1h from 2025-12-16, clipped to 2026-03-01 US and
           2026-05-09 Xetra for 15m; 1d/1w complete; no 4h). Lookups and subscription answers
           recorded for step 4. The catalog still serves the old list until 2026-12-17 08:02 UTC.
```

# Result of Steps 1 and 3 (2026-12-16)

```text
Step 1     the five folders downloaded on the Pi (no confirmed gaps) and copied into
           ~/marketdata/tradingview (17 MB, manifests left out); symbols.json of the Pi replaces
           the old one there (TEAM and TSLA stay as folders, unused). Fixtures (112 kB) in
           tests/fixtures/marketdata/tradingview: SAP 15m/1h/1d/1w (with the European summer time
           change in 1h, 2026-03-27/30) and AAPL (the US change, 2026-03-06/09), symbols.json.
           SAP on 2026-12-15 shows the Downloader's example: 15m close 183.42, 1d close 183.58.
Step 3     HeaderCandleFileReader (columns by name, ISO 8601 UTC with Z, empty values only in
           optional columns, header required); CandleFileReaders picks the reader by source
           (binance; tradingview and yahoo: header); AssetImporter refuses the files of a source
           without a known format (MD6). The port ICandleFileReader stays one format.
Tests      HeaderCandleFileReaderTests (14, on the real fixtures and written files),
           TradingViewImportTests (SAP imported in 15m/1h/1d/1w, no errors).
```

# Result of Step 4 (2026-12-16)

```text
Contracts  CatalogResponse and SymbolLookupResponse copied again (Currency; the rest unchanged).
Domain     SymbolInfo.Currency and .Exchange (optional, at the end).
Workspace  script 0008: assets.currency, assets.exchange (NULL for existing assets).
Client     currency mapped from catalog and lookup; an exchange session whose time zone or hours
           cannot be read is InvalidData at the lookup, so no asset is stored with it.
Assets     tradingview chartable; AddAssetCommand/AddAssetRequest carry the exchange of the
           picked catalog entry (P5); the history and the subscription have the asset's
           timeframes (AssetTimeframes: no 4h for exchange hours); without the Downloader a
           tradingview symbol is refused with asset.needsDownloader (AS2, no fixed list).
Responses  SymbolResponse and SymbolDetailsResponse with Currency; AssetResponse and
           WatchlistRowResponse with Currency, Exchange, ExchangeHours; watchlist figures along
           the session (pulled forward from step 5).
Fixtures   recorded-2026-12-16-lookup-XETR-SAP/NASDAQ-AAPL.json from the Pi;
           catalog-tradingview-sap.json written from the interface document (the Pi's new
           catalog is served from 2026-12-17 08:02 UTC; record it then).
Tests      client (recorded SAP lookup, currency, unreadable time zone, catalog with exchange and
           currency), repository (currency and exchange kept), handlers (a stock without 4h with
           exchange and currency; tradingview without the Downloader). The upgrade test from
           version 6 now inserts its asset as that build did.
```

# Result of Step 5 (2026-12-16)

```text
Candles    CandleSeriesReader cuts the current candle along the session (CandlePeriods); for an
           asset with exchange hours the current 1w is built from the closed days of the 1d file
           plus the current day (P1), and CandleSeriesPage.CurrentWithoutVolume is set for the
           current 1d and 1w; /api/candles sends that volume as null (V is double?[] now, P3).
           4h of a stock is 422 because the asset has no 4h (AssetTimeframes).
Sync       SyncSchedule.NextDue with the periods: for exchange hours only from the open until an
           hour after the close, Monday to Friday local (holidays checked in vain, P4); assets
           with only daily candles and crypto keep the plain due times. CandlePeriods.SessionOpen
           is public for it.
Tests      reader on the SAP fixtures plus a written 15m file of 2026-12-16 (current hour from
           09:00 Berlin, current day without volume, the week from Monday's and Tuesday's
           official days plus Wednesday, no 4h); handler (AAPL: the current day's volume null);
           schedule (Xetra winter and summer, after the close, the weekend).
```

# Result of Step 6 (2026-12-16)

```text
Chart      CandleColumns.v and Bar.volume may be null: the histogram gets an empty place, the
module     legend leaves out "Vol" (Vitest: bars.test.ts). typecheck and 253 tests pass.
Web        the picker offers binance and tradingview, shows exchange and currency of a match and
           of the chosen symbol, and sends the exchange of the catalog entry with the add (P5);
           assets list with exchange and currency; watchlist row with the currency after the
           close; chart title "SAP SE  tradingview · Xetra · EUR" (AssetLabels, unit test);
           timeframe buttons are the asset's (no 4h); the range tool (SC22) is neither shown nor
           enabled for exchange hours.
Browser    checked in the dev run of step 7 against the Pi's Downloader instead of a fake one
           (Q1 allows it): SAP 1d, the assets page and the Stocks watchlist, no console errors.
```

# Result of Step 7 (2026-12-16)

```text
Dev run    WSL, fresh workspace in the scratchpad, Downloader of the Pi with client
           tradeviewer-dev, frozen copy brought up to date by rsync (read only on the Pi).
           At start AS7 ended the five dev subscriptions (no assets in the new workspace); they
           were added again through the Api with their exchange and subscribed anew without 4h,
           with no more history than the Downloader held (15m 90 days, 1h 2025-12-16, 1d/1w
           complete). Import of the five within seconds.
           SAP at 15:40 UTC: 1d ends with the current day 183 / 183 / 178.24 / 178.82, volume
           null, after Tuesday's official 183.58; 1w = Monday and Tuesday from the 1d file plus
           today (high 185.78, volume null); 4h 422; row 178.82 EUR -2.59 % against 183.58.
           The catalog of today is still the old list (no Xetra, no currency): searching Xetra
           in the picker waits for the new list of 2026-12-17 08:02 UTC; the lookup already
           gives currency and session.
Sync       followed 15:42-16:18 UTC, the frozen copy rsynced every minute: the 15:30 candles of
           SAP and AAPL were served at 16:01, the 15:45 ones at 16:16 (data about 15 minutes
           late, as the Downloader says); no errors in the log.
NF1/NF2    WSL, tools/browser/measure-stock.mjs (SAP and AAPL, 15m/1h/1d/1w): click to paint
           worst 117 ms, median 78 ms (target 150 ms); zoom, pan and crosshair at 60 fps without
           a request. On the Pi only with the owner's go-ahead.
Docker     tzdata installed explicitly in the runtime image (the base image has it too, 2026f);
           the amd64 image builds and holds Europe/Berlin and America/New_York.
Docs       architecture 5 (SymbolInfo, AssetTimeframes, CandlePeriods, RowFigures), 6 (readers
           per source, sync window, current candle of stocks, no adding without the Downloader),
           9 (add with exchange), 10 (null volume, title line, no range tool), 11 (script 0008);
           README (adding a stock needs the Downloader); runbook section 1 (Downloader, tzdata);
           knowledge (TradeViewer charts tradingview).
Open       the owner's look; recording the new tradingview catalog after 2026-12-17 08:02 UTC
           (a test with a recorded answer); the tradeviewer-dev subscriptions end when the epic
           is done; Pi deployment with DOWNLOADER_ENABLED=true after the owner's go-ahead.
```

