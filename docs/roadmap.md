# TradeViewer - Roadmap

Releases and the status of their epics. What an epic contains is in docs/backlog.md.

Status values: open, in progress, done (with date).

## V1 - Charts on the Downloader's Data

Usable without a running EWTS instance. The Scenario Editor needs only EWTS's file format and
its converted expert scenarios; the Test-Run Viewer needs the test-run files EWTS writes.

| Epic | Status |
|------|--------|
| Solution Foundation | done (2026-11-14) |
| Workspace Persistence | done (2026-11-15) |
| Assets and Market Data | done (2026-11-15) |
| Price Chart | done (2026-11-16) |
| Scenario Editor | open |
| Watchlists | done (2026-11-16) |
| Drawing Tools | done (2026-11-17) |
| Symbol Catalog | done (2026-11-17) |
| Test-Run Viewer | open |
| Indicators | done (2026-11-18) |
| Downloader Monitoring | done (2026-11-18) |

## V2 - EWTS

Starts when EWTS provides its required interface.

| Epic | Status |
|------|--------|
| EWTS Instances | open |
| Analysis Overlays | open |
| Test Runs | open |
| Alerts | open |

## Later

Not planned; each needs a specification change first.

- Stocks and ETFs: the Downloader provides US and Xetra stocks and ETFs through `tradingview`,
  its stock source (since 2026-12-16; docs/knowledge/downloader-interface.md, TradingView).
  TradeViewer needs the header format, exchange sessions in two time zones, the currency of an
  asset, and daily and weekly candles (also the current one, MD8) taken from their own files,
  never built from intraday ones. Decision 0008 has to be revisited first: it assumed the sources
  lack 4h, but tradingview delivers it (with a 30-minute 17:00 bar at Xetra). Then the picker
  offers `tradingview`
- Forex and commodities: Forex is prepared at the Downloader and switched off (built 4h from 1h,
  MD3); commodities wait for their asset class at the Downloader
- Walk Forward runs (when EWTS provides them)
- Journal and trades of EWTS
