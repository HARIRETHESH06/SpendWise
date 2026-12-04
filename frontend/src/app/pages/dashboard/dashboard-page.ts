import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { EMPTY, catchError, switchMap, tap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import {
  barPercent,
  budgetMessage,
  budgetTone,
  categoryColor,
  changeLabel,
  currentMonth,
  errorMessage,
  formatCompact,
  formatMoney,
  monthLabel,
  monthShort,
  pieGradient,
  shiftMonth,
} from '../../core/helpers';
import { Dashboard } from '../../core/models';

@Component({
  selector: 'app-dashboard-page',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <header class="page-head">
      <p class="eyebrow">Dashboard</p>
      <h1>Where your money goes</h1>
    </header>

    <div class="month-nav" role="group" aria-label="Choose month">
      <button type="button" class="btn" (click)="move(-1)" aria-label="Previous month">‹</button>
      <strong aria-live="polite">{{ label() }}</strong>
      <button type="button" class="btn" (click)="move(1)" [disabled]="isCurrent()" aria-label="Next month">›</button>
    </div>

    @if (error()) {
      <div class="alert" role="alert">{{ error() }}</div>
    }

    @if (loading() && !data()) {
      <p class="muted">Loading your dashboard…</p>
    } @else if (data(); as d) {
      <div class="stats">
        <div class="card stat">
          <span class="stat-label">Spent this month</span>
          <span class="stat-value">{{ money(d.total) }}</span>
          <span class="muted small">{{ change(d.changePercent) }}</span>
        </div>
        <div class="card stat">
          <span class="stat-label">Top category</span>
          <span class="stat-value">{{ d.topCategory ?? '—' }}</span>
        </div>
        <div class="card stat">
          <span class="stat-label">Expenses</span>
          <span class="stat-value">{{ d.expenseCount }}</span>
        </div>
      </div>

      <section class="card" aria-labelledby="budget-title" [attr.data-tone]="tone()">
        <h2 id="budget-title">Monthly budget</h2>

        @if (d.budget.amount !== null) {
          <div class="budget-head">
            <span>{{ money(d.budget.spent) }} of {{ money(d.budget.amount) }}</span>
            <strong class="budget-pct">{{ d.budget.percentUsed }}%</strong>
          </div>
          <div
            class="meter big"
            role="progressbar"
            aria-label="Budget used"
            aria-valuemin="0"
            aria-valuemax="100"
            [attr.aria-valuenow]="clamp(d.budget.percentUsed)"
          >
            <div class="meter-fill" [style.width.%]="clamp(d.budget.percentUsed)"></div>
          </div>
        }

        <p class="budget-msg" [class.budget-alert]="d.budget.status === 'warning' || d.budget.status === 'over'" role="status">
          {{ budgetText() }}
        </p>

        <form class="budget-form" (submit)="$event.preventDefault(); saveBudget()" novalidate>
          <label for="budget" class="sr-only">Monthly budget in rupees</label>
          <input id="budget" type="number" min="0" step="100" inputmode="decimal" [formControl]="budgetInput" placeholder="e.g. 20000" />
          <button type="submit" class="btn btn-primary" [disabled]="savingBudget()">
            {{ savingBudget() ? 'Saving…' : d.budget.amount === null ? 'Set budget' : 'Update budget' }}
          </button>
          @if (d.budget.amount !== null) {
            <button type="button" class="btn" (click)="removeBudget()" [disabled]="savingBudget()">Remove</button>
          }
        </form>
        @if (budgetError()) {
          <small class="err">{{ budgetError() }}</small>
        }
      </section>

      @if (d.expenseCount === 0) {
        <div class="card empty">
          <p><strong>No expenses in {{ label() }}.</strong></p>
          <p class="muted">Add one and your charts will appear here.</p>
          <a routerLink="/" class="btn btn-primary">Add an expense</a>
        </div>
      } @else {
        <section class="card" aria-labelledby="cat-title">
          <h2 id="cat-title">By category</h2>
          <div class="pie-wrap">
            <div class="pie" [style.background]="pie()" role="img" [attr.aria-label]="pieDescription()">
              <div class="pie-hole">
                <span class="muted small">Total</span>
                <strong>{{ money(d.total) }}</strong>
              </div>
            </div>

            <ul class="legend">
              @for (c of d.byCategory; track c.category) {
                <li>
                  <span class="dot" [style.background]="color(c.category)" aria-hidden="true"></span>
                  <span class="legend-name">{{ c.category }}</span>
                  <span class="legend-val">{{ money(c.total) }} <span class="muted">· {{ c.percent }}%</span></span>
                </li>
              }
            </ul>
          </div>
        </section>
      }

      <section class="card" aria-labelledby="trend-title">
        <h2 id="trend-title">Last 6 months</h2>
        <div class="bars" role="img" [attr.aria-label]="barsDescription()">
          @for (m of d.lastSixMonths; track m.month) {
            <div class="bar-col" [class.current]="m.month === d.month">
              <span class="bar-val">{{ m.total > 0 ? compact(m.total) : '' }}</span>
              <div class="bar" [style.height.%]="bar(m.total)"></div>
              <span class="bar-lbl">{{ short(m.month) }}</span>
            </div>
          }
        </div>
      </section>
    }
  `,
})
export class DashboardPage {
  private readonly api = inject(ApiService);

  protected readonly money = formatMoney;
  protected readonly compact = formatCompact;
  protected readonly short = monthShort;
  protected readonly color = categoryColor;
  protected readonly change = changeLabel;

  protected readonly month = signal(currentMonth());
  protected readonly data = signal<Dashboard | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal('');

  protected readonly budgetInput = new FormControl<number | null>(null);
  protected readonly savingBudget = signal(false);
  protected readonly budgetError = signal('');

  protected readonly label = computed(() => monthLabel(this.month()));
  protected readonly isCurrent = computed(() => this.month() >= currentMonth());
  protected readonly tone = computed(() => budgetTone(this.data()?.budget.status ?? 'none'));
  protected readonly pie = computed(() => pieGradient(this.data()?.byCategory ?? []));
  private readonly maxBar = computed(() => Math.max(0, ...(this.data()?.lastSixMonths ?? []).map((m) => m.total)));

  constructor() {
    // Whenever the month changes, load that month. switchMap ignores an older, slower answer.
    toObservable(this.month)
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set('');
        }),
        switchMap((month) =>
          this.api.dashboard(month).pipe(
            catchError((err) => {
              this.error.set(errorMessage(err));
              this.loading.set(false);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((d) => {
        this.data.set(d);
        this.budgetInput.setValue(d.budget.amount);
        this.loading.set(false);
      });
  }

  protected move(delta: number): void {
    const next = shiftMonth(this.month(), delta);
    if (next <= currentMonth()) this.month.set(next);
  }

  protected clamp(percent: number): number {
    return Math.min(100, Math.max(0, percent));
  }

  protected bar(total: number): number {
    return barPercent(total, this.maxBar());
  }

  protected budgetText(): string {
    const b = this.data()?.budget;
    return b ? budgetMessage(b.status, b.percentUsed, b.remaining) : '';
  }

  protected pieDescription(): string {
    const cats = this.data()?.byCategory ?? [];
    return 'Spending by category: ' + cats.map((c) => `${c.category} ${c.percent}%`).join(', ');
  }

  protected barsDescription(): string {
    const months = this.data()?.lastSixMonths ?? [];
    return 'Spending per month: ' + months.map((m) => `${monthLabel(m.month)} ${formatMoney(m.total)}`).join(', ');
  }

  protected saveBudget(): void {
    const value = this.budgetInput.value;
    if (value === null || value === undefined || Number(value) <= 0) {
      this.budgetError.set('Enter a budget greater than 0, or use Remove.');
      return;
    }
    this.sendBudget(Number(value));
  }

  protected removeBudget(): void {
    this.sendBudget(null);
  }

  private sendBudget(amount: number | null): void {
    this.budgetError.set('');
    this.savingBudget.set(true);
    this.api.setBudget(amount).subscribe({
      next: () => {
        this.savingBudget.set(false);
        // Re-fetch so the bar and the message use the server's numbers.
        this.api.dashboard(this.month()).subscribe({
          next: (d) => {
            this.data.set(d);
            this.budgetInput.setValue(d.budget.amount);
          },
          error: (err) => this.error.set(errorMessage(err)),
        });
      },
      error: (err) => {
        this.budgetError.set(errorMessage(err));
        this.savingBudget.set(false);
      },
    });
  }
}
