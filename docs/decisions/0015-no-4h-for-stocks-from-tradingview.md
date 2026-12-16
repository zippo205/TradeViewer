# 0015 - No 4h for Stocks, Also When the Source Delivers It

Status: accepted (2026-12-16, owner). Adds to 0008; 0008 stays as written.

## Context

Decision 0008 left out 4h for assets with exchange hours and assumed the stock sources do not
deliver it ("yahoo has no 4h"), so the only question was whether to build it. Since 2026-12-16
the Downloader's stock source is `tradingview` (docs/knowledge/downloader-interface.md,
TradingView), and it delivers 4h for every stock and ETF, laid along the session:

- US (09:30 to 16:00 New York): candles at 09:30 and 13:30, the second of 2.5 hours.
- Xetra (09:00 to 17:30 Berlin): candles at 09:00, 13:00 and 17:00, the last of half an hour.

These are the candles 0008 rejected building, now delivered ready-made; at Xetra one in three
covers an eighth of the others.

## Decision

1. **An asset with exchange hours has no 4h, whatever the source delivers.** The chart's button
   stays disabled, the candle endpoint answers 4h as a timeframe the asset does not have, and
   the asset is not subscribed with 4h at the Downloader.
2. The other timeframes of 0008 and 0009 stay: 15m, 1h as delivered, 1d and 1w.
3. EWTS keeps 1d as the context timeframe of such an asset (0008, point 5).

## Rejected

- Showing tradingview's 4h as delivered: the reasons of 0008 hold for a delivered candle as for a
  built one, and at Xetra more strongly (4h, 4h, 30 minutes a day).
- Subscribing 4h without showing it: storage and download time for candles nobody reads; neither
  TradeViewer nor EWTS uses 4h for such an asset.

## Consequences

- AS3 subscribes the timeframes the asset has, not all of the source (specification).
- When a source changes, what counts is still the session of the asset, not the source or the
  asset class (0008).
