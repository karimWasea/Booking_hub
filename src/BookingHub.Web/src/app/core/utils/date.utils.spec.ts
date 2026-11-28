import {
  addDaysIso,
  calculateNights,
  calculateWeekendAwareTotal,
  countWeekendNights,
} from './date.utils';

describe('date.utils', () => {
  it('adds days correctly including the Unix epoch date 1970-01-01', () => {
    expect(addDaysIso('1970-01-01', 1)).toBe('1970-01-02');
    expect(addDaysIso('2027-01-30', 3)).toBe('2027-02-02');
  });

  it('returns the original input when date is invalid', () => {
    expect(addDaysIso('not-a-date', 2)).toBe('not-a-date');
    expect(addDaysIso('2027-02-30', 1)).toBe('2027-02-30');
  });

  it('calculates positive nights and returns 0 when checkOut is not after checkIn', () => {
    expect(calculateNights('2027-01-10', '2027-01-13')).toBe(3);
    expect(calculateNights('2027-01-10', '2027-01-10')).toBe(0);
    expect(calculateNights('2027-01-13', '2027-01-10')).toBe(0);
  });

  describe('countWeekendNights', () => {
    it('counts Friday and Saturday UTC nights exclusively', () => {
      // 2027-01-01 is Friday, 2027-01-02 is Saturday, 2027-01-03 is Sunday
      expect(countWeekendNights('2027-01-01', '2027-01-02')).toBe(1); // Fri
      expect(countWeekendNights('2027-01-01', '2027-01-03')).toBe(2); // Fri, Sat
      expect(countWeekendNights('2027-01-02', '2027-01-04')).toBe(1); // Sat, Sun
      expect(countWeekendNights('2027-01-07', '2027-01-10')).toBe(2); // Thu, Fri, Sat
    });

    it('returns 0 for weekday-only stays including check-out on Friday morning', () => {
      // 2027-01-03 (Sun) to 2027-01-08 (Fri) -> nights: Sun, Mon, Tue, Wed, Thu
      expect(countWeekendNights('2027-01-03', '2027-01-08')).toBe(0);
      expect(countWeekendNights('2027-01-10', '2027-01-13')).toBe(0);
    });

    it('counts multiple weekends across multi-week stays', () => {
      // 14 nights starting Friday 2027-01-01 -> 2 full weeks -> 4 weekend nights
      expect(countWeekendNights('2027-01-01', '2027-01-15')).toBe(4);
    });

    it('returns 0 for invalid or non-positive date ranges', () => {
      expect(countWeekendNights('2027-01-01', '2027-01-01')).toBe(0);
      expect(countWeekendNights('2027-01-05', '2027-01-01')).toBe(0);
      expect(countWeekendNights('invalid', '2027-01-05')).toBe(0);
      expect(countWeekendNights('2027-01-01', '2027-02-30')).toBe(0);
    });
  });

  describe('calculateWeekendAwareTotal', () => {
    it('charges base rate for weekday-only stays', () => {
      // Sun, Mon, Tue -> 3 regular nights @ $150 = $450
      expect(calculateWeekendAwareTotal('2027-01-10', '2027-01-13', 150)).toBe(450);
    });

    it('applies +20% surcharge to Friday and Saturday nights', () => {
      // Thu ($150) + Fri ($180) + Sat ($180) = $510
      expect(calculateWeekendAwareTotal('2027-01-07', '2027-01-10', 150)).toBe(510);
      // Fri ($120) + Sat ($120) = $240 for $100/night base
      expect(calculateWeekendAwareTotal('2027-01-01', '2027-01-03', 100)).toBe(240);
    });

    it('rounds weekend nightly rate to 2 decimal places matching WeekendPricingPolicy', () => {
      // $99.99 * 1.20 = 119.988 -> rounded to 119.99
      // Thu (99.99) + Fri (119.99) + Sat (119.99) = 339.97
      expect(calculateWeekendAwareTotal('2027-01-07', '2027-01-10', 99.99)).toBe(339.97);
      // $100.10 * 1.20 = 120.12 (tests IEEE-754 precision)
      expect(calculateWeekendAwareTotal('2027-01-01', '2027-01-02', 100.1)).toBe(120.12);
    });

    it('returns 0 for invalid ranges or non-positive prices', () => {
      expect(calculateWeekendAwareTotal('2027-01-05', '2027-01-01', 150)).toBe(0);
      expect(calculateWeekendAwareTotal('2027-01-01', '2027-01-03', 0)).toBe(0);
      expect(calculateWeekendAwareTotal('2027-01-01', '2027-01-03', -100)).toBe(0);
      expect(calculateWeekendAwareTotal('bad-date', '2027-01-03', 150)).toBe(0);
    });
  });
});
