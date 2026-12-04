import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { filterParams } from './api.service';
import { isTokenExpired } from './auth.service';
import {
  barPercent,
  budgetMessage,
  budgetTone,
  categoryColor,
  changeLabel,
  currentMonth,
  errorMessage,
  formatDate,
  formatMoney,
  monthLabel,
  monthShort,
  pieGradient,
  shiftMonth,
  todayIso,
} from './helpers';
import { CategoryTotal } from './models';

/** Builds a fake (unsigned) JWT whose payload has the given expiry in seconds. */
function fakeJwt(expSeconds: number): string {
  const encode = (o: object) => btoa(JSON.stringify(o)).replace(/=/g, '');
  return `${encode({ alg: 'HS256' })}.${encode({ exp: expSeconds })}.sig`;
}

const slice = (category: string, total: number): CategoryTotal => ({ category, total, count: 1, percent: 0 });

describe('dates', () => {
  it('uses the local date, not UTC', () => {
    // 1 Jan 2027, 00:30 local time: a UTC-based version would say 31 Dec 2026 in zones ahead of UTC.
    const d = new Date(2027, 0, 1, 0, 30);
    expect(todayIso(d)).toBe('2027-01-01');
    expect(currentMonth(d)).toBe('2027-01');
  });

  it('shifts months across year boundaries', () => {
    expect(shiftMonth('2026-12', 1)).toBe('2027-01');
    expect(shiftMonth('2026-01', -1)).toBe('2025-12');
    expect(shiftMonth('2026-06', -5)).toBe('2026-01');
    expect(shiftMonth('2026-06', 0)).toBe('2026-06');
  });

  it('formats month and day labels', () => {
    expect(monthLabel('2026-12')).toBe('December 2026');
    expect(monthShort('2026-03')).toBe('Mar');
    expect(formatDate('2026-12-04')).toBe('4 Dec 2026');
  });

  it('does not crash on odd input', () => {
    expect(monthLabel('nonsense')).toBe('nonsense');
    expect(formatDate('nonsense')).toBe('nonsense');
  });
});

describe('formatMoney', () => {
  it('formats rupees with Indian grouping', () => {
    expect(formatMoney(1234.5).replace(/\s/g, '')).toBe('₹1,234.50');
    expect(formatMoney(100000).replace(/\s/g, '')).toBe('₹1,00,000');
    expect(formatMoney(450).replace(/\s/g, '')).toBe('₹450');
  });

  it('treats missing values as zero', () => {
    expect(formatMoney(null).replace(/\s/g, '')).toBe('₹0');
  });
});

describe('pieGradient', () => {
  it('sizes slices by share and ends exactly at 100%', () => {
    const css = pieGradient([slice('Food', 300), slice('Travel', 100)]);
    expect(css).toBe(`conic-gradient(${categoryColor('Food')} 0% 75%, ${categoryColor('Travel')} 75% 100%)`);
  });

  it('shows a plain ring when there is no data', () => {
    expect(pieGradient([])).toContain('var(--line)');
    expect(pieGradient([slice('Food', 0)])).toContain('var(--line)');
  });

  it('has no gap at the end when shares do not divide evenly', () => {
    const css = pieGradient([slice('Food', 1), slice('Travel', 1), slice('Bills', 1)]);
    expect(css.endsWith('100%)')).toBe(true);
  });

  it('falls back to the "Other" colour for unknown categories', () => {
    expect(categoryColor('Pets')).toBe(categoryColor('Other'));
  });
});

describe('barPercent', () => {
  it('scales against the tallest bar with a visible minimum', () => {
    expect(barPercent(100, 100)).toBe(100);
    expect(barPercent(50, 100)).toBe(50);
    expect(barPercent(1, 1000)).toBe(3);
  });

  it('is zero for no spending or no data', () => {
    expect(barPercent(0, 100)).toBe(0);
    expect(barPercent(10, 0)).toBe(0);
  });
});

describe('budget helpers', () => {
  it('maps status to a tone', () => {
    expect(budgetTone('ok')).toBe('good');
    expect(budgetTone('warning')).toBe('ok');
    expect(budgetTone('over')).toBe('low');
    expect(budgetTone('none')).toBe('none');
  });

  it('writes a clear message for each state', () => {
    expect(budgetMessage('none', 0, null)).toContain('No budget set');
    expect(budgetMessage('warning', 85, 1500).replace(/\s/g, '')).toContain('85%');
    expect(budgetMessage('over', 120, -200).replace(/\s/g, '')).toContain('Overbudgetby₹200');
    expect(budgetMessage('ok', 40, 6000).replace(/\s/g, '')).toContain('₹6,000left');
  });

  it('describes the change from last month', () => {
    expect(changeLabel(12.5)).toBe('+12.5% vs last month');
    expect(changeLabel(-3)).toBe('-3% vs last month');
    expect(changeLabel(0)).toBe('Same as last month');
    expect(changeLabel(null)).toContain('No spending last month');
  });
});

describe('filterParams', () => {
  it('skips empty values and trims the rest', () => {
    const p = filterParams({ month: '2026-12', category: '', search: '  uber ' }, { page: 2, pageSize: 10 });
    expect(p.get('month')).toBe('2026-12');
    expect(p.has('category')).toBe(false);
    expect(p.get('search')).toBe('uber');
    expect(p.get('page')).toBe('2');
    expect(p.get('pageSize')).toBe('10');
  });
});

describe('isTokenExpired', () => {
  const now = Date.UTC(2026, 0, 1);

  it('is false for a token that expires in the future', () => {
    expect(isTokenExpired(fakeJwt(now / 1000 + 3600), now)).toBe(false);
  });

  it('is true for a token that already expired', () => {
    expect(isTokenExpired(fakeJwt(now / 1000 - 1), now)).toBe(true);
  });

  it('is true for garbage or a token without exp', () => {
    expect(isTokenExpired('not-a-token', now)).toBe(true);
    expect(isTokenExpired(`${btoa('{}')}.${btoa('{}')}.x`, now)).toBe(true);
  });
});

describe('errorMessage', () => {
  it('explains an unreachable server', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 0 }))).toContain('Cannot reach the server');
  });

  it('uses the API problem title', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 400, error: { title: 'Nope.' } }))).toBe('Nope.');
  });

  it('joins ASP.NET validation errors', () => {
    const err = new HttpErrorResponse({ status: 400, error: { errors: { Amount: ['Too small.'], Date: ['Required.'] } } });
    expect(errorMessage(err)).toBe('Too small. Required.');
  });

  it('falls back to a generic message', () => {
    expect(errorMessage(new Error('x'))).toContain('Something went wrong');
  });
});
