# Downloader Interface

Everything TradeViewer needs from the Market Data Downloader (../Downloader): the files it
reads and the control API it calls. How TradeViewer uses them is in docs/architecture.md,
chapters Market Data and Downloader Integration.

The Downloader owns this interface. Its specification (../Downloader/docs/specification.md) is
the original; this document is TradeViewer's view of it, last compared on 2026-12-16.

Scope today: crypto from `binance`, and US and Xetra stocks and ETFs from `tradingview` (the
Downloader's stock source for the starting phase, its decision 0007 amended 2026-12-16; deployed
on home8). TradeViewer charts binance and tradingview (decision 0016). `yahoo` stays a test and
comparison source.
Forex is prepared at the Downloader and switched off.

TradingView is an unofficial source: when it changes or blocks its endpoint, the source is
`unavailable` until a paid provider replaces it. TradeViewer must not assume it is permanent.

---

# Output Layout

```text
<RootPath>/                                 output root (MarketData:RootPath), read only
└── <source>/                               lower case: binance, tradingview, yahoo
    ├── symbols.json                        metadata of the symbols of this source
    └── <SYMBOL>/                           upper case: BTCUSDT, NASDAQ-AAPL, XETR-SAP
        ├── manifest.json                   Downloader internal, never read
        ├── manifest.recent.json            Downloader internal, never read
        └── <timeframe>/                    15m, 1h, 4h, 1d, 1w (later 1m, 5m, 12h, 1M)
            └── <SYMBOL>-<timeframe>-<period>.csv
```

A missing symbol or timeframe folder means "no data". A missing root path or source folder
(e.g. the output root is not mounted) is a configuration error, never "no data".

The folder name is the one the Downloader suggests (`symbol` in the catalog and the lookup). It
is a name, not data: never parse it. Exchange, display name and currency come from the API or
`symbols.json`.

## Rules for All Sources

- Only **closed** candles are written; the candle in progress never is.
- All times are UTC.
- Intraday candles carry the real open time of the bar. Daily, weekly and monthly candles open
  at 00:00 UTC of their trading date (weekly: the Monday, monthly: the 1st).
- Within a file, open times are strictly increasing without duplicates; low <= open, close <=
  high; volume >= 0; prices > 0. A violation is invalid data, reported with file name and line
  number, never skipped silently.
- A file contains exactly the candles whose open time lies in its period (UTC).
- Files are written atomically: first `<name>.csv.part`, then renamed. Read only `*.csv`.
- Files are rewritten as a whole: the file of the current period grows about every 15 minutes,
  a provisional file is replaced by the official one, a corporate action rewrites past files.
  Any file can change.
- Candles that never existed at the source (outages, days without trading) are missing. The
  Downloader never fills candles, and neither does TradeViewer.

## symbols.json

```json
{
  "version": 1,
  "symbols": {
    "BTCUSDT": {
      "assetClass": "crypto", "displayName": "BTC/USDT", "tickSize": 0.01, "source": "binance",
      "session": { "type": "continuous", "timeZone": "UTC" },
      "sourceTimeframes": ["15m", "1h", "4h", "1d", "1w"]
    },
    "XETR-SAP": {
      "assetClass": "stock", "displayName": "SAP SE", "tickSize": 0.01, "currency": "EUR",
      "source": "tradingview", "exchangeTimezone": "Europe/Berlin",
      "session": { "type": "exchange", "timeZone": "Europe/Berlin", "open": "09:00", "close": "17:30" },
      "sourceTimeframes": ["15m", "1h", "4h", "1d", "1w"]
    }
  }
}
```

- `version`: additive changes keep it, an incompatible change raises it. A reader that does not
  know the version stops with a clear message.
- `assetClass`: `crypto`, `stock`, `etf`, `forex`.
- `currency` (optional, added 2026-12-16): the price currency as the source states it (`USD`,
  `EUR`); left out when unknown (Binance), and in metadata fetched before 2026-12-16 until the
  symbol is looked up again.
- `session`: how candles are aligned when a timeframe is aggregated. `open` and `close` are the
  regular hours in local time of `timeZone`; early closes and holidays are not listed.
- `sourceTimeframes`: what the source provides, not what is downloaded.
- Unknown fields are ignored.

TradeViewer takes this metadata from the lookup of the control API when an asset is added;
`symbols.json` is the same information on disk.

---

# File Formats

## Binance Spot (source `binance`), in use

```text
intraday, 1d    <SYMBOL>-<tf>-<yyyy-MM-dd>.csv      one file per day        BTCUSDT-15m-2026-11-04.csv
1w              <SYMBOL>-<tf>-<yyyy-MM>.csv         one file per month      BTCUSDT-1w-2026-11.csv
```

The original Binance kline format: 12 columns, comma separated, no header row.

```text
 0 open time      3 low        6 close time                  9 taker buy base volume
 1 open           4 close      7 quote asset volume         10 taker buy quote volume
 2 high           5 volume     8 number of trades           11 ignore
```

TradeViewer reads columns 0 to 5.

- **Time unit:** milliseconds before 2025-01-01, **microseconds** from 2025-01-01. Rows the
  Downloader fills from the REST API are in milliseconds also after 2025, so one file can mix
  units. Detect the unit per value: >= 10^14 is microseconds.
- Decimals with `.` as separator; prices have up to 8 decimals.
- Session `continuous`, UTC.
- Recent days are provisional files from the REST API, replaced by the official files about a
  day later.
- Real outages exist (e.g. 2021-08-13 02:00-06:15 UTC) and are reported as `missingUpstream`.

## Header Format (stocks, ETFs, Forex; sources `tradingview` and `yahoo`), not read yet

```text
intraday        <SYMBOL>-<tf>-<yyyy-MM-dd>.csv      one file per day        XETR-SAP-15m-2026-12-15.csv
1d              <SYMBOL>-<tf>-<yyyy-MM>.csv         one file per month      XETR-SAP-1d-2026-12.csv
1w, 1M          <SYMBOL>-<tf>-<yyyy>.csv            one file per year       XETR-SAP-1w-2026.csv
```

```text
timestamp,open,high,low,close,volume
2026-10-01T13:30:00Z,415.2,416.0,414.9,415.7,1203400
```

- Header row; `timestamp` ISO 8601 UTC with `Z`; optional columns by name (`open_interest`,
  `funding_rate`, `bid_volume`, `ask_volume`).
- Session `exchange` (stocks, ETFs): exchange time zone with open and close; intraday candles
  follow the session open; no candles outside trading hours, at weekends and on holidays, and
  these are not gaps. Splits rewrite past files.
- Session `newYorkClose` (Forex): the trading day runs 17:00 to 17:00 America/New_York; a daily
  candle is labelled with its closing date; daily and 4h candles are built from the 1h files.
- Prices are written without trailing zeros (`519.81`); volume is 0 when a bar has none.

## TradingView (source `tradingview`), stock source

US stocks and ETFs (Nasdaq, NYSE, NYSE American, NYSE Arca) and Xetra stocks and ETFs, in the
header format above. Timeframes 15m, 1h, 4h, 1d and 1w for every symbol, 4h included (only
`yahoo` lacks 4h).

| Exchange | Session (local) | Time zone | Currency |
|----------|-----------------|-----------|----------|
| US       | 09:30-16:00     | America/New_York | USD |
| Xetra    | 09:00-17:30     | Europe/Berlin    | mostly EUR; some USD and GBP |

- **Intraday bars follow the session open and end at the close at the latest.** US: the last 1h
  bar (15:30) covers 30 minutes, the 4h bars open at 09:30 and 13:30 (the second covers 2.5
  hours). Xetra: 15m bars 09:00 to 17:15, 1h 09:00 to 17:00, 4h at 09:00, 13:00 and 17:00 Berlin
  time, the 17:00 bar covering only 17:00-17:30. No bar for the closing auction.
- **Daily and weekly candles are the source's own, not the sum of the intraday ones.** Read them
  from the 1d and 1w files; never build them from intraday candles. Xetra: the daily candle
  includes the closing auction after 17:30, so close and volume differ from the 15m bars (SAP
  2026-12-15: close 183.58 against 183.42, volume 1.83M against 0.94M). US: the intraday volume
  is that of one venue, about 8 % of the daily volume.
- Daily and weekly candles are labelled 00:00 UTC of the trading date (weekly: the Monday), as
  for every source.
- **Prices are in the symbol's currency** (`currency`); a chart shows it.
- Data is **delayed about 15 minutes**. A trading day counts as over 30 minutes after the close.
- History is split-adjusted; a split rewrites past files.
- Holes inside stock files are **not reported as gaps** yet (open at the Downloader); closed
  market hours, weekends and holidays are no gaps anyway.

Binance futures files (not provided yet) have the 12 columns of spot **with** a header row and
stay in milliseconds; a reader skips a header row and detects the unit per value.

---

# Control API

HTTP and JSON, no authentication. All paths start with `/api/v1/`; within v1 changes are only
additive, so a client ignores unknown fields. Times are ISO 8601 UTC with `Z`, dates
`yyyy-MM-dd`, timeframes as codes (`15m`, `1w`), names and enum values camelCase.

Errors are problem details (RFC 9457):

```text
400  invalid input
404  unknown client, subscription or symbol
422  symbol unknown at the source
503  source unreachable
```

The request and response records are defined in the Downloader's `Downloader.Contracts`
project and copied unchanged into TradeViewer (architecture, Downloader Integration).

```text
GET    /api/v1/sources/{source}/symbols?q=&assetClass=&limit=      search the symbol catalog of a source
GET    /api/v1/sources/{source}/symbols/{sourceSymbol}            look up one symbol, without subscribing
PUT    /api/v1/clients/{client}/subscriptions/{source}/{symbol}   subscribe or replace the subscription
DELETE /api/v1/clients/{client}/subscriptions/{source}/{symbol}   unsubscribe: 204, 404 if not subscribed
GET    /api/v1/clients/{client}/subscriptions                     the client's subscriptions
GET    /api/v1/subscriptions                                      all clients, merged per (source, symbol)
GET    /api/v1/status                                             service state, cycles, queue, sources
GET    /api/v1/cycles?limit={n}                                   update cycles, newest first (default 20, max 200)
GET    /api/v1/status/{source}/{symbol}                           coverage per timeframe, gaps, last change
GET    /api/v1/status/{source}/{symbol}/changes?after={n}         files changed after change number n
GET    /health                                                    liveness
```

## Symbol Catalog

Since 2026-11-17 (the Downloader's decision 0008). `GET /api/v1/sources/binance/symbols?q=btc&limit=50`
(`CatalogResponse`):

```json
{ "source": "binance", "refreshedAt": "2026-11-17T07:29:48Z", "total": 112, "truncated": true,
  "symbols": [ { "sourceSymbol": "BTCUSDT", "symbol": "BTCUSDT", "displayName": "BTC / USDT",
                 "assetClass": "crypto", "exchange": null } ] }
```

For tradingview (`?q=sap`):

```json
{ "sourceSymbol": "XETR:SAP", "symbol": "XETR-SAP", "displayName": "SAP SE",
  "assetClass": "stock", "exchange": "Xetra", "currency": "EUR" }
```

- Sources: `binance` (all spot symbols that trade, crypto), `tradingview` (about 15 400 US and
  Xetra stocks and ETFs with the exchange in front: `NASDAQ:AAPL`, `NYSE:BRK.B`, `AMEX:SPY`,
  `XETR:SAP`; folder names `NASDAQ-AAPL`, `NYSE-BRK-B`, `AMEX-SPY`, `XETR-SAP`), `yahoo` (US
  stocks and ETFs, share classes with a dash such as `BRK-B`, and forex pairs such as
  `EURUSD=X`). Test issues, preferred stock, warrants, rights and units are left out.
- `q`: the start of the ticker, with or without its exchange (`sap` finds `NYSE:SAP` in USD and
  `XETR:SAP` in EUR; `.` and `-` are the same: `brk-b` finds `NYSE:BRK.B`), the start of the
  folder name, or any part of the name; up to 40 characters. `assetClass` (optional): `crypto`,
  `stock`, `etf`, `forex`; `limit` 1 to 500, default 50.
- `exchange`: `Nasdaq`, `NYSE`, `NYSE American`, `NYSE Arca` (both NYSE American and NYSE Arca
  have the prefix `AMEX`), `Xetra`; null for crypto and forex.
- `currency` (added 2026-12-16): the price currency (`USD`, `EUR`), null for crypto and forex.
- `total` counts all matches; `truncated: true` means more matched than were returned.
- An unknown source is 404; a source without a list yet (just started, first refresh failed)
  answers 200 with an empty list and `refreshedAt: null`; invalid parameters are 400.
- `sourceSymbol` is the ticker, for the lookup and the body of the subscription; `symbol` is the
  folder name the Downloader suggests, for the path of the subscription and the status; `exchange`
  is null for crypto and forex. The catalog does not promise candles: the lookup is the check.
- The list is refreshed once a day; `/api/v1/status` reports it under `catalogs`.
- On home8 the new tradingview list (Xetra, ETFs, folder names with the exchange, currency) is
  served from about 2026-12-17 08:02 UTC; before that the old US stock list answers, with folder
  names without the exchange (`AAPL`) and no currency. The lookup already gives the new names.

## Lookup

`GET /api/v1/sources/binance/symbols/BTCUSDT` (`SymbolLookupResponse`):

```json
{ "source": "binance", "symbol": "BTCUSDT", "sourceSymbol": "BTCUSDT", "assetClass": "crypto",
  "displayName": "BTC/USDT", "tickSize": 0.01, "exchangeTimezone": null,
  "session": { "type": "continuous", "timeZone": "UTC", "open": null, "close": null },
  "sourceTimeframes": ["15m", "1h", "4h", "1d", "1w"],
  "earliest": { "1d": "2017-08-17" } }
```

`symbol` is the folder name the Downloader suggests; `sourceSymbol` is the ticker at the source
(Binance: the same; Yahoo e.g. `EURUSD` and `EURUSD=X`; TradingView e.g. `XETR-SAP` and
`XETR:SAP`). `earliest` holds the first available date per timeframe. 422 for an unknown
symbol, 503 when the source is unreachable.

A stock has `"exchangeTimezone": "Europe/Berlin"`, `"session": { "type": "exchange", "timeZone":
"Europe/Berlin", "open": "09:00", "close": "17:30" }` and `"currency": "EUR"` (added
2026-12-16, left out when unknown).

The flow for adding a symbol: search the catalog, look the entry up, then subscribe with the
catalog's `sourceSymbol` in the body and its `symbol` in the path.

## Subscribe

`PUT /api/v1/clients/tradeviewer/subscriptions/binance/BTCUSDT` (`SubscriptionRequest`):

```json
{ "sourceSymbol": "BTCUSDT", "timeframes": ["15m", "1h", "4h", "1d", "1w"],
  "historyFrom": null, "historyFromByTimeframe": { "15m": "2023-01-01" },
  "assetClass": null }
```

Response 200 (`SubscriptionResponse`):

```json
{ "source": "binance", "symbol": "BTCUSDT", "sourceSymbol": "BTCUSDT", "assetClass": "crypto",
  "sourceTimeframes": ["15m", "1h", "4h", "1d", "1w"],
  "timeframes": [
    { "timeframe": "15m", "status": "accepted", "historyFrom": "2023-01-01", "clipped": false },
    { "timeframe": "1d",  "status": "accepted", "historyFrom": "2017-08-17", "clipped": true } ] }
```

- The path takes the folder name (`symbol`); the ticker at the source goes in the body as
  `sourceSymbol` (default: the symbol of the path). For binance both are the same; for
  `NYSE:BRK.B` the path is `.../tradingview/NYSE-BRK-B`.
- Idempotent; replaces this client's subscription to the symbol completely. Other clients are
  not affected. A client needs no registration.
- `historyFrom` applies to all timeframes, `historyFromByTimeframe` overrides it. Without a
  date the Downloader's defaults apply: 1d and 1w complete history, 4h and 1h 2 years, 15m
  1 year. There is no end date. More history is a later PUT with an earlier date.
- `status` per timeframe: `accepted` or `unsupported` (the source does not provide it; the
  client aggregates it). `clipped: true`: the requested start lay before what the source
  provides; `historyFrom` is then the effective start.
- The symbol is checked at the source synchronously: 422 or 503, nothing is stored then.
- The Downloader downloads what is missing on its own, recent data first.

## Unsubscribe

`DELETE /api/v1/clients/tradeviewer/subscriptions/binance/BTCUSDT`: 204, or 404 if there was no
subscription. Updates stop when no client subscribes any more; files are never deleted.

## Service Status

`GET /api/v1/status` (`ServiceStatusResponse`):

```text
state               running
startedAt, version
lastCycle           startedAt, finishedAt, result, jobsPlanned, message
                    result: running, ok, partial, failed, interrupted, skipped
nextCycleAt
queue               recent, backfill, retryMissing, running, failed
sources[]           source, state, lastSuccessAt, lastError, lastErrorAt, retryAt
                    state: ok, rateLimited (until retryAt), unavailable (after 3 failed requests)
consistencyCheck    lastRunAt, problems (weekly file check; null before the first run)
catalogs[]          source, refreshedAt, symbolCount, lastError, lastErrorAt (the symbol catalog per
                    source; null refreshedAt before the first refresh; added 2026-11, missing in an
                    older Downloader)
```

## All Subscriptions

`GET /api/v1/subscriptions` (list of `MergedSubscriptionResponse`): every subscribed symbol once,
merged over all clients.

```json
[ { "source": "binance", "symbol": "BTCUSDT", "sourceSymbol": "BTCUSDT", "subscribedBy": ["ewts", "tradeviewer"],
    "timeframes": [ { "timeframe": "1d", "wantedFrom": null, "subscribedBy": ["ewts", "tradeviewer"] } ] } ]
```

- `wantedFrom` is the earliest start any client wants; null from the first available day.
- Only timeframes the source supports are listed.

## Symbol Status

`GET /api/v1/status/binance/BTCUSDT` (`SymbolStatusResponse`):

```json
{ "source": "binance", "symbol": "BTCUSDT", "subscribedBy": ["tradeviewer", "ewts"], "lastChange": 48213,
  "timeframes": [
    { "timeframe": "15m", "wantedFrom": "2019-01-01",
      "coveredFrom": "2019-01-01T00:00:00Z", "coveredTo": "2026-11-04T15:15:00Z",
      "lastChange": 48213, "lastChangedAt": "2026-11-04T15:30:31Z",
      "latestFile": "15m/BTCUSDT-15m-2026-11-04.csv", "pendingJobs": 0,
      "gaps": [ { "from": "2021-08-13T02:00:00Z", "to": "2021-08-13T06:30:00Z", "reason": "missingUpstream" } ],
      "lastError": null } ] }
```

- `coveredTo` and gap `to` are exclusive.
- Gap reasons: `missingUpstream` (confirmed by the source, never filled), `unavailable` (before
  the source's history limit), `pending` (not downloaded yet).
- `lastChange` of the symbol is what a client polls.

## Changes

Every write that changes a file gets a service-wide, strictly increasing change number.

`GET /api/v1/status/binance/BTCUSDT/changes?after=48100` (`SymbolChangesResponse`):

```json
{ "lastChange": 48213, "complete": true,
  "changes": [
    { "change": 48150, "timeframe": "1d",  "file": "1d/BTCUSDT-1d-2026-11-03.csv",   "kind": "replaced", "at": "2026-11-04T02:00:12Z" },
    { "change": 48213, "timeframe": "15m", "file": "15m/BTCUSDT-15m-2026-11-04.csv", "kind": "updated",  "at": "2026-11-04T15:30:31Z" } ] }
```

- `file` is relative to the symbol folder.
- `kind`: `new`, `updated` (the current period grew), `replaced` (a past file was rewritten).
- Changes are kept 30 days. For an older `after` the response has `complete: false`: the client
  treats every file of the symbol as changed.
- There are no notifications; clients poll.
