import { HttpErrorResponse } from '@angular/common/http';
import { BudgetState, CategoryTotal } from './models';

export type Tone = 'good' | 'ok' | 'low' | 'none';

// ---------------------------------------------------------------- money

const WHOLE = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 0, maximumFractionDigits: 0 });
const WITH_PAISE = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2, maximumFractionDigits: 2 });

/**
 * 450 -> "₹450", 1234.5 -> "₹1,234.50". Whole amounts hide the ".00", amounts with paise always show two digits.
 * Change 'en-IN' / 'INR' above to use another currency.
 */
export function formatMoney(amount: number | null | undefined): string {
  const value = amount ?? 0;
  return (Number.isInteger(value) ? WHOLE : WITH_PAISE).format(value);
}

const COMPACT = new Intl.NumberFormat('en', { notation: 'compact', maximumFractionDigits: 1 });

/** 12500 -> "₹12.5K". Short form for chart labels. */
export function formatCompact(amount: number): string {
  return `₹${COMPACT.format(amount)}`;
}

// ---------------------------------------------------------------- dates
// Dates travel as plain "yyyy-MM-dd" strings. We never use `new Date("2026-12-04")` for them because that is
// read as UTC midnight and can show the previous day in time zones behind UTC.

function pad(n: number): string {
  return String(n).padStart(2, '0');
}

/** The user's own "today" as yyyy-MM-dd (local time, not UTC). */
export function todayIso(now = new Date()): string {
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}

/** The user's current month as yyyy-MM. */
export function currentMonth(now = new Date()): string {
  return todayIso(now).slice(0, 7);
}

/** "2026-12" + 1 -> "2027-01"; "2026-01" - 1 -> "2025-12". */
export function shiftMonth(month: string, delta: number): string {
  const [y, m] = month.split('-').map(Number);
  const index = y * 12 + (m - 1) + delta;
  return `${Math.floor(index / 12)}-${pad((index % 12) + 1)}`;
}

const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December'];

/** "2026-12" -> "December 2026". */
export function monthLabel(month: string): string {
  const [y, m] = month.split('-').map(Number);
  return MONTHS[m - 1] ? `${MONTHS[m - 1]} ${y}` : month;
}

/** "2026-12" -> "Dec" (for chart axes). */
export function monthShort(month: string): string {
  const m = Number(month.split('-')[1]);
  return MONTHS[m - 1]?.slice(0, 3) ?? month;
}

/** "2026-12-04" -> "4 Dec 2026". */
export function formatDate(iso: string): string {
  const [y, m, d] = iso.split('-').map(Number);
  return MONTHS[m - 1] ? `${d} ${MONTHS[m - 1].slice(0, 3)} ${y}` : iso;
}

// ---------------------------------------------------------------- categories & charts

const CATEGORY_COLORS: Record<string, string> = {
  Food: '#0f766e',
  Travel: '#2563eb',
  Shopping: '#c026d3',
  Bills: '#b45309',
  Entertainment: '#dc2626',
  Health: '#16a34a',
  Education: '#7c3aed',
  Other: '#6b7280',
};

export function categoryColor(category: string): string {
  return CATEGORY_COLORS[category] ?? CATEGORY_COLORS['Other'];
}

/**
 * CSS for a donut/pie chart: "conic-gradient(#0f766e 0% 40%, #2563eb 40% 100%)".
 * Slices are sized by their share of the total, so it needs no chart library.
 */
export function pieGradient(slices: CategoryTotal[]): string {
  const total = slices.reduce((sum, s) => sum + s.total, 0);
  if (total <= 0) return 'conic-gradient(var(--line) 0% 100%)';

  let start = 0;
  const parts = slices.map((s, i) => {
    // The last slice ends exactly at 100% so rounding never leaves a gap.
    const end = i === slices.length - 1 ? 100 : start + (s.total / total) * 100;
    const part = `${categoryColor(s.category)} ${round(start)}% ${round(end)}%`;
    start = end;
    return part;
  });
  return `conic-gradient(${parts.join(', ')})`;
}

function round(n: number): number {
  return Math.round(n * 100) / 100;
}

/** Bar height as a percentage of the tallest bar; non-zero values get a visible minimum. */
export function barPercent(value: number, max: number): number {
  if (max <= 0 || value <= 0) return 0;
  return Math.max(3, Math.round((value / max) * 100));
}

/** Colour tone for the budget bar. Always shown together with words, never colour alone. */
export function budgetTone(status: BudgetState): Tone {
  switch (status) {
    case 'ok':
      return 'good';
    case 'warning':
      return 'ok';
    case 'over':
      return 'low';
    default:
      return 'none';
  }
}

export function budgetMessage(status: BudgetState, percent: number, remaining: number | null): string {
  switch (status) {
    case 'ok':
      return `${formatMoney(remaining)} left this month.`;
    case 'warning':
      return `Careful: you have used ${Math.round(percent)}% of your budget. ${formatMoney(remaining)} left.`;
    case 'over':
      return `Over budget by ${formatMoney(Math.abs(remaining ?? 0))}.`;
    default:
      return 'No budget set. Add one to get a warning before you overspend.';
  }
}

/** "+12.5% vs last month" / "-3% vs last month" / "No data for last month". */
export function changeLabel(changePercent: number | null): string {
  if (changePercent === null) return 'No spending last month to compare with';
  if (changePercent === 0) return 'Same as last month';
  return `${changePercent > 0 ? '+' : ''}${changePercent}% vs last month`;
}

// ---------------------------------------------------------------- errors

/** Turns whatever the API (or the network) throws into one friendly sentence. */
export function errorMessage(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return 'Cannot reach the server. Make sure the API is running on http://localhost:5080.';
    }
    const body = err.error;
    // ASP.NET validation errors: { errors: { Field: ["message", ...] } }
    if (body?.errors && typeof body.errors === 'object') {
      return Object.values(body.errors as Record<string, string[]>).flat().join(' ');
    }
    if (body?.title) return body.title as string;
  }
  return 'Something went wrong. Please try again.';
}
