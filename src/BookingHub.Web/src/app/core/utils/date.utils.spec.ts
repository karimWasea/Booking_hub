import { addDaysIso, calculateNights } from './date.utils';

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
});
