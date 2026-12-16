-- The currency of an asset's prices (USD, EUR) as its source states it, and the exchange it is listed on as the
-- symbol catalog names it (Nasdaq, NYSE, NYSE American, NYSE Arca, Xetra); decision 0016. NULL when unknown:
-- binance states no currency, and every asset added before has neither.
ALTER TABLE assets ADD COLUMN currency TEXT;
ALTER TABLE assets ADD COLUMN exchange TEXT;
