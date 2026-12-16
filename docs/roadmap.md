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
| Scenario Editor | done (2026-12-16) |
| Watchlists | done (2026-11-16) |
| Drawing Tools | done (2026-11-17) |
| Symbol Catalog | done (2026-11-17) |
| Stocks and ETFs | in progress |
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

- Scenarios of stocks and ETFs: wait for an agreement with EWTS on the timeframes of their
  levels (decision 0016)
- Forex and commodities: Forex is prepared at the Downloader and switched off (built 4h from 1h,
  MD3); commodities wait for their asset class at the Downloader
- Walk Forward runs (when EWTS provides them)
- Journal and trades of EWTS
