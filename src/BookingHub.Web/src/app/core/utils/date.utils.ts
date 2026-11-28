const MS_PER_DAY = 86_400_000;

export function formatUtcDateInput(date: Date): string {
  const year = date.getUTCFullYear();
  const month = String(date.getUTCMonth() + 1).padStart(2, '0');
  const day = String(date.getUTCDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

export function todayUtcIso(): string {
  return formatUtcDateInput(new Date());
}

export function addDaysIso(isoDate: string, days: number): string {
  const parsed = parseIsoDateUtc(isoDate);
  if (parsed === null) {
    return isoDate;
  }
  return formatUtcDateInput(new Date(parsed + days * MS_PER_DAY));
}

export function calculateNights(checkIn: string, checkOut: string): number {
  const start = parseIsoDateUtc(checkIn);
  const end = parseIsoDateUtc(checkOut);
  if (start === null || end === null || end <= start) {
    return 0;
  }
  return Math.round((end - start) / MS_PER_DAY);
}

export function countWeekendNights(checkInIso: string, checkOutIso: string): number {
  const start = parseIsoDateUtc(checkInIso);
  const end = parseIsoDateUtc(checkOutIso);
  if (start === null || end === null || end <= start) {
    return 0;
  }

  let weekendNights = 0;
  for (let ts = start; ts < end; ts += MS_PER_DAY) {
    const dayOfWeek = new Date(ts).getUTCDay();
    if (dayOfWeek === 5 || dayOfWeek === 6) {
      weekendNights++;
    }
  }
  return weekendNights;
}

export function calculateWeekendAwareTotal(
  checkInIso: string,
  checkOutIso: string,
  pricePerNight: number,
): number {
  const totalNights = calculateNights(checkInIso, checkOutIso);
  if (totalNights <= 0 || !Number.isFinite(pricePerNight) || pricePerNight <= 0) {
    return 0;
  }

  const weekendNights = countWeekendNights(checkInIso, checkOutIso);
  const regularNights = totalNights - weekendNights;
  const weekendNightPrice = round2(pricePerNight * 1.2);

  return round2(regularNights * pricePerNight + weekendNights * weekendNightPrice);
}

function round2(value: number): number {
  return Math.round((value + Number.EPSILON) * 100) / 100;
}

function parseIsoDateUtc(isoDate: string): number | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(isoDate.trim());
  if (!match) {
    return null;
  }
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const timestamp = Date.UTC(year, month - 1, day);
  const check = new Date(timestamp);
  if (
    check.getUTCFullYear() !== year ||
    check.getUTCMonth() !== month - 1 ||
    check.getUTCDate() !== day
  ) {
    return null;
  }
  return timestamp;
}
