# 0016 - Stocks and ETFs from TradingView

Status: accepted (2026-12-16, owner). Adds to 0008, 0009 and 0015.

## Context

The Downloader provides US stocks and ETFs (Nasdaq, NYSE, NYSE American, NYSE Arca) and Xetra
stocks and ETFs through its source `tradingview` (docs/knowledge/downloader-interface.md,
TradingView). Stocks are the first assets with exchange hours that TradeViewer charts. They differ
from crypto in ways the requirements did not cover:

- A trading day runs in the exchange's time zone (New York 09:30 to 16:00, Berlin 09:00 to 17:30);
  there are no candles at night, at weekends and on holidays.
- A daily candle is the source's own and not the sum of the intraday candles: at Xetra it
  includes the closing auction, at US exchanges the intraday volume is that of one venue (about
  8 % of the day's).
- Prices are in the symbol's currency (USD, EUR), and one ticker can be listed in two (NYSE:SAP
  in USD, XETR:SAP in EUR).
- The catalog holds about 15 400 symbols.

## Decision

1. **Source:** `tradingview` is offered for stocks and ETFs. `yahoo` stays a test source of the
   Downloader and is not offered; Forex stays out.
2. **Times stay UTC** (MD7), also for stocks: a US trading day shows as 14:30 to 21:00 (13:30 to
   20:00 in the US summer), Xetra as 08:00 to 16:30 (07:00 to 15:30 in summer).
3. **Daily and weekly candles are read from their files**, never built from intraday candles.
4. **The current candle** (MD8) of 1d and 1w is built from the 15m candles for its prices, but
   shown **without volume**; the Downloader's candle replaces it as soon as it exists.
5. **The daily change** of a watchlist row (AS6) compares with the close of the previous trading
   day in the 1d file, not with a day cut at 00:00 UTC.
6. **The currency is shown** in the watchlist row, in the chart's title line and in the symbol
   picker, there together with the exchange.
7. **Checks for new data** (MD2) follow the session: during trading hours and until the trading
   day counts as over (30 minutes after the close), then once more for the day's 1d candle; none
   at night and at weekends.
8. **No scenarios for stocks yet:** the Scenario Editor's levels need 4h, which stocks do not
   have (0015), and the chain of an asset with exchange hours is not agreed with EWTS. The tool
   "scenario from a range" (SC22) is not offered on a stock chart.
9. **No fixed symbol list** for `tradingview`: stocks are added while the Downloader is reachable;
   an asset already added keeps working from its files without it.

## Rejected

- Showing the exchange's time on the axes: drawings, scenarios and EWTS work in UTC; a second
  time mode would touch every page. It can come later as a display option.
- No current daily candle for stocks: during the trading day the chart would not show the day's
  move at all.
- The current daily candle with the volume of the 15m candles: at US exchanges it would show about
  a tenth of the real volume and jump at the close.
- A fixed list of the about 15 400 tradingview symbols shipped with TradeViewer: it would age, and
  without the Downloader a new stock would have no data anyway.

## Consequences

- The header format of the Downloader, exchange sessions in two time zones and the currency of an
  asset are read and stored (epic Stocks and ETFs).
- Scenarios of stocks wait for an agreement with EWTS on the timeframes of their levels.
