import { Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { errorMessage, todayIso } from '../../core/helpers';
import { Expense, ExpenseInput } from '../../core/models';

const EXAMPLES = ['Swiggy 450', 'Uber 220 yesterday', 'Electricity bill 1,200', 'Netflix 649 2 days ago'];

/**
 * The "add / edit an expense" card.
 *  - Quick add: type a sentence, the AI fills in the fields.
 *  - Manual form: the same fields typed by hand. The AI result is never saved blindly; you check it first.
 */
@Component({
  selector: 'app-expense-editor',
  imports: [ReactiveFormsModule],
  template: `
    <section class="card" aria-labelledby="editor-title">
      <h2 id="editor-title">{{ editing() ? 'Edit expense' : 'Add an expense' }}</h2>

      @if (!editing()) {
        <!-- Plain (submit): this form has no [formGroup], so Angular's (ngSubmit) event does not exist here. -->
        <form (submit)="$event.preventDefault(); parse()" novalidate>
          <div class="field">
            <label for="quick">Type it the way you'd say it</label>
            <div class="quick">
              <input
                id="quick"
                type="text"
                [formControl]="quickText"
                placeholder="e.g. Swiggy 450 or Uber 220 yesterday"
                autocomplete="off"
                maxlength="300"
              />
              <button type="submit" class="btn btn-primary" [disabled]="parsing() || !quickText.value.trim()">
                {{ parsing() ? 'Reading…' : 'Add with AI' }}
              </button>
            </div>
            <div class="chips" aria-label="Examples">
              @for (e of examples; track e) {
                <button type="button" class="chip-btn" (click)="useExample(e)">{{ e }}</button>
              }
            </div>
          </div>
        </form>
        @if (!formOpen()) {
          <button type="button" class="btn btn-ghost" (click)="openManual()">or enter it manually</button>
        }
      }

      @if (parseError()) {
        <div class="alert" role="alert">{{ parseError() }}</div>
      }

      @if (formOpen()) {
        @if (aiNote()) {
          <p class="followup-note" role="status">{{ aiNote() }}</p>
        }

        <form [formGroup]="form" (ngSubmit)="save()" novalidate>
          <div class="grid-2">
            <div class="field">
              <label for="amount">Amount (₹)</label>
              <input id="amount" type="number" inputmode="decimal" step="0.01" min="0.01" formControlName="amount" />
              @if (invalid('amount')) {
                <small class="err">Enter an amount greater than 0.</small>
              }
            </div>

            <div class="field">
              <label for="date">Date</label>
              <input id="date" type="date" formControlName="date" />
              @if (invalid('date')) {
                <small class="err">Choose a date.</small>
              }
            </div>
          </div>

          <div class="grid-2">
            <div class="field">
              <label for="category">Category</label>
              <select id="category" formControlName="category">
                @for (c of categories(); track c) {
                  <option [value]="c">{{ c }}</option>
                }
              </select>
            </div>

            <div class="field">
              <label for="description">What was it for?</label>
              <input id="description" type="text" formControlName="description" maxlength="200" />
              @if (invalid('description')) {
                <small class="err">Add a short description.</small>
              }
            </div>
          </div>

          @if (error()) {
            <div class="alert" role="alert">{{ error() }}</div>
          }

          <div class="actions">
            <button type="submit" class="btn btn-primary" [disabled]="saving()">
              {{ saving() ? 'Saving…' : editing() ? 'Save changes' : 'Save expense' }}
            </button>
            <button type="button" class="btn" (click)="cancel()">Cancel</button>
          </div>
        </form>
      }
    </section>
  `,
})
export class ExpenseEditor {
  private readonly api = inject(ApiService);
  private readonly fb = inject(FormBuilder);

  /** The expense being edited, or null when adding a new one. */
  readonly editing = input<Expense | null>(null);
  readonly categories = input.required<string[]>();
  readonly saved = output<void>();
  readonly cancelled = output<void>();

  protected readonly examples = EXAMPLES;
  protected readonly quickText = new FormControl('', { nonNullable: true });

  protected readonly formOpen = signal(false);
  protected readonly parsing = signal(false);
  protected readonly saving = signal(false);
  protected readonly parseError = signal('');
  protected readonly error = signal('');
  protected readonly aiNote = signal('');
  private fromAi = false;

  protected readonly form = this.fb.nonNullable.group({
    amount: [null as number | null, [Validators.required, Validators.min(0.01)]],
    category: ['Other'],
    description: ['', [Validators.required, Validators.maxLength(200)]],
    date: [todayIso(), [Validators.required]],
  });

  constructor() {
    // When the page asks us to edit a row, load it into the form.
    effect(() => {
      const expense = this.editing();
      if (!expense) return;
      untracked(() => {
        this.form.setValue({
          amount: expense.amount,
          category: expense.category,
          description: expense.description,
          date: expense.date,
        });
        this.fromAi = expense.createdByAi;
        this.aiNote.set('');
        this.parseError.set('');
        this.error.set('');
        this.formOpen.set(true);
      });
    });
  }

  protected useExample(text: string): void {
    this.quickText.setValue(text);
  }

  protected invalid(control: 'amount' | 'description' | 'date'): boolean {
    const c = this.form.controls[control];
    return c.invalid && (c.touched || c.dirty);
  }

  protected openManual(): void {
    this.resetForm();
    this.formOpen.set(true);
  }

  /** Ask the API (and through it the AI) to read the sentence. Nothing is saved yet. */
  protected parse(): void {
    const text = this.quickText.value.trim();
    if (!text) return;

    this.parseError.set('');
    this.parsing.set(true);
    this.api.parseExpense(text, todayIso()).subscribe({
      next: (p) => {
        this.form.setValue({ amount: p.amount, category: p.category, description: p.description, date: p.date });
        this.fromAi = true;
        this.aiNote.set(
          `${p.aiMode === 'gemini' ? 'Gemini' : 'Demo AI'} filled this in. Check it, change anything that's wrong, then save.`,
        );
        this.formOpen.set(true);
        this.parsing.set(false);
      },
      error: (err) => {
        this.parseError.set(errorMessage(err));
        this.parsing.set(false);
      },
    });
  }

  protected save(): void {
    this.error.set('');
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const v = this.form.getRawValue();
    const body: ExpenseInput = {
      amount: Number(v.amount),
      category: v.category,
      description: v.description.trim(),
      date: v.date,
      createdByAi: this.fromAi,
    };

    const current = this.editing();
    const request$ = current ? this.api.updateExpense(current.id, body) : this.api.createExpense(body);

    this.saving.set(true);
    request$.subscribe({
      next: () => {
        this.saving.set(false);
        this.resetForm();
        this.formOpen.set(false);
        this.quickText.setValue('');
        this.saved.emit();
      },
      error: (err) => {
        this.error.set(errorMessage(err));
        this.saving.set(false);
      },
    });
  }

  protected cancel(): void {
    this.resetForm();
    this.formOpen.set(false);
    this.parseError.set('');
    this.cancelled.emit();
  }

  private resetForm(): void {
    this.form.reset({ amount: null, category: 'Other', description: '', date: todayIso() });
    this.fromAi = false;
    this.aiNote.set('');
    this.error.set('');
  }
}
