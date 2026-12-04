import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { EMPTY, Subject, catchError, debounceTime, switchMap, tap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { categoryColor, currentMonth, errorMessage, formatDate, formatMoney } from '../../core/helpers';
import { Expense, ExpenseFilter, ExpenseList } from '../../core/models';
import { ExpenseEditor } from './expense-editor';

const PAGE_SIZE = 10;
const FALLBACK_CATEGORIES = ['Food', 'Travel', 'Shopping', 'Bills', 'Entertainment', 'Health', 'Education', 'Other'];

@Component({
  selector: 'app-expenses-page',
  imports: [ReactiveFormsModule, ExpenseEditor],
  template: `
    <header class="page-head">
      <p class="eyebrow">Expenses</p>
      <h1>Track what you spend</h1>
      <p class="muted">Type an expense in plain words and the AI picks the category for you.</p>
    </header>

    <app-expense-editor
      [categories]="categories()"
      [editing]="editing()"
      (saved)="onSaved()"
      (cancelled)="editing.set(null)"
    />

    <section class="card" aria-labelledby="list-title">
      <div class="row list-head">
        <h2 id="list-title">Your expenses</h2>
        <button type="button" class="btn" (click)="exportCsv()" [disabled]="exporting() || !list()?.total">
          {{ exporting() ? 'Preparing…' : 'Download CSV' }}
        </button>
      </div>

      <form class="filters" [formGroup]="filters" (submit)="$event.preventDefault()">
        <div class="field">
          <label for="f-month">Month</label>
          <input id="f-month" type="month" formControlName="month" />
        </div>
        <div class="field">
          <label for="f-cat">Category</label>
          <select id="f-cat" formControlName="category">
            <option value="">All categories</option>
            @for (c of categories(); track c) {
              <option [value]="c">{{ c }}</option>
            }
          </select>
        </div>
        <div class="field">
          <label for="f-search">Search</label>
          <input id="f-search" type="search" formControlName="search" placeholder="e.g. uber" />
        </div>
      </form>

      @if (error()) {
        <div class="alert" role="alert">{{ error() }}</div>
      }

      @if (loading() && !list()) {
        <p class="muted">Loading your expenses…</p>
      } @else if (list(); as l) {
        @if (l.items.length === 0) {
          <div class="empty">
            <p><strong>No expenses found.</strong></p>
            <p class="muted">
              {{ hasFilter() ? 'Try clearing the filters.' : 'Add your first expense above, for example "Swiggy 450".' }}
            </p>
          </div>
        } @else {
          <p class="muted summary-line" aria-live="polite">
            {{ l.total }} {{ l.total === 1 ? 'expense' : 'expenses' }} · total <strong>{{ money(l.totalAmount) }}</strong>
          </p>

          <div class="table-wrap">
            <table>
              <caption class="sr-only">Your expenses, newest first</caption>
              <thead>
                <tr>
                  <th scope="col">Date</th>
                  <th scope="col">What</th>
                  <th scope="col">Category</th>
                  <th scope="col" class="num">Amount</th>
                  <th scope="col"><span class="sr-only">Actions</span></th>
                </tr>
              </thead>
              <tbody>
                @for (e of l.items; track e.id) {
                  <tr>
                    <td>{{ date(e.date) }}</td>
                    <td class="wrap">
                      {{ e.description }}
                      @if (e.createdByAi) {
                        <span class="tag tag-accent" title="The category was suggested by AI">AI</span>
                      }
                    </td>
                    <td>
                      <span class="dot" [style.background]="color(e.category)" aria-hidden="true"></span>{{ e.category }}
                    </td>
                    <td class="num">{{ money(e.amount) }}</td>
                    <td>
                      <div class="actions-cell">
                        <button type="button" class="link" (click)="edit(e)">Edit</button>
                        <button type="button" class="link-danger" (click)="remove(e)" [disabled]="busyId() === e.id">
                          Delete
                        </button>
                      </div>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>

          @if (pageCount() > 1) {
            <nav class="pager" aria-label="Pages">
              <button type="button" class="btn" (click)="go(page() - 1)" [disabled]="page() <= 1">Previous</button>
              <span class="muted">Page {{ page() }} of {{ pageCount() }}</span>
              <button type="button" class="btn" (click)="go(page() + 1)" [disabled]="page() >= pageCount()">Next</button>
            </nav>
          }
        }
      }
    </section>
  `,
})
export class ExpensesPage implements OnInit {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly money = formatMoney;
  protected readonly date = formatDate;
  protected readonly color = categoryColor;

  protected readonly categories = signal<string[]>(FALLBACK_CATEGORIES);
  protected readonly list = signal<ExpenseList | null>(null);
  protected readonly page = signal(1);
  protected readonly loading = signal(false);
  protected readonly error = signal('');
  protected readonly editing = signal<Expense | null>(null);
  protected readonly busyId = signal<number | null>(null);
  protected readonly exporting = signal(false);

  protected readonly pageCount = computed(() => {
    const l = this.list();
    return l ? Math.max(1, Math.ceil(l.total / PAGE_SIZE)) : 1;
  });

  protected readonly filters = this.fb.nonNullable.group({
    month: [currentMonth()],
    category: [''],
    search: [''],
  });

  /** Every reload goes through this stream; switchMap drops the answer of an older, slower request. */
  private readonly reload$ = new Subject<void>();

  ngOnInit(): void {
    this.api.systemInfo().subscribe({
      next: (info) => this.categories.set(info.categories),
      error: () => {
        /* keep the built-in list */
      },
    });

    this.reload$
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set('');
        }),
        switchMap(() =>
          this.api.listExpenses(this.currentFilter(), this.page(), PAGE_SIZE).pipe(
            catchError((err) => {
              this.error.set(errorMessage(err));
              this.loading.set(false);
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        // Deleted the last row of the last page? Step back one page instead of showing an empty page.
        if (result.items.length === 0 && result.total > 0 && this.page() > 1) {
          this.page.set(this.page() - 1);
          this.reload$.next();
          return;
        }
        this.list.set(result);
        this.loading.set(false);
      });

    // Changing a filter goes back to page 1. Typing in the search box waits 300 ms so we don't call the API per key.
    this.filters.valueChanges
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.page.set(1);
        this.reload$.next();
      });

    this.reload$.next();
  }

  protected hasFilter(): boolean {
    const f = this.filters.getRawValue();
    return !!(f.category || f.search.trim());
  }

  protected go(page: number): void {
    this.page.set(Math.min(Math.max(1, page), this.pageCount()));
    this.reload$.next();
  }

  protected edit(expense: Expense): void {
    this.editing.set(expense);
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  protected onSaved(): void {
    this.editing.set(null);
    this.reload$.next();
  }

  protected remove(expense: Expense): void {
    if (!window.confirm(`Delete "${expense.description}" (${formatMoney(expense.amount)})?`)) return;

    this.busyId.set(expense.id);
    this.api.deleteExpense(expense.id).subscribe({
      next: () => {
        this.busyId.set(null);
        if (this.editing()?.id === expense.id) this.editing.set(null);
        this.reload$.next();
      },
      error: (err) => {
        this.busyId.set(null);
        this.error.set(errorMessage(err));
      },
    });
  }

  protected exportCsv(): void {
    this.exporting.set(true);
    this.api.exportCsv(this.currentFilter()).subscribe({
      next: (blob) => {
        // Make a temporary link to the file in memory and click it, which makes the browser save it.
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `expenses-${this.filters.controls.month.value || 'all'}.csv`;
        a.click();
        URL.revokeObjectURL(url);
        this.exporting.set(false);
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.exporting.set(false);
      },
    });
  }

  private currentFilter(): ExpenseFilter {
    const f = this.filters.getRawValue();
    return { month: f.month, category: f.category, search: f.search };
  }
}
