import { describe, expect, it } from "vitest";
import { sameBar, toBarPage } from "./bars";

describe("toBarPage", () => {
  it("turns the columns into bars, oldest first", () => {
    const page = toBarPage({ t: [0, 900], o: [1, 2], h: [3, 4], l: [0.5, 1.5], c: [2, 3], v: [10, 20], partial: false });

    expect(page.bars).toEqual([
      { time: 0, open: 1, high: 3, low: 0.5, close: 2, volume: 10 },
      { time: 900, open: 2, high: 4, low: 1.5, close: 3, volume: 20 },
    ]);
    expect(page.partial).toBe(false);
  });

  it("keeps a missing volume as null: the current day of a stock (decision 0016)", () => {
    const page = toBarPage({ t: [0, 86400], o: [1, 2], h: [3, 4], l: [0.5, 1.5], c: [2, 3], v: [1_830_000, null], partial: true });

    expect(page.bars[1]!.volume).toBeNull();
    expect(page.partial).toBe(true);
    expect(sameBar(page.bars[1]!, { ...page.bars[1]!, volume: 0 })).toBe(false);
  });
});
