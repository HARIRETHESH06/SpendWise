import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/helpers';

@Component({
  selector: 'app-auth-page',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <section class="card auth">
      <p class="eyebrow">{{ isLogin() ? 'Welcome back' : 'Get started' }}</p>
      <h1>{{ isLogin() ? 'Log in to your expenses' : 'Create your account' }}</h1>
      <p class="muted">
        Type an expense in plain words, let AI pick the category, and see where your money goes.
      </p>

      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        @if (!isLogin()) {
          <div class="field">
            <label for="name">Name</label>
            <input id="name" type="text" formControlName="name" autocomplete="name" />
            @if (invalid('name')) {
              <small class="err">Please enter your name (at least 2 characters).</small>
            }
          </div>
        }

        <div class="field">
          <label for="email">Email</label>
          <input id="email" type="email" formControlName="email" autocomplete="email" />
          @if (invalid('email')) {
            <small class="err">Enter a valid email address.</small>
          }
        </div>

        <div class="field">
          <label for="password">Password</label>
          <input
            id="password"
            type="password"
            formControlName="password"
            [autocomplete]="isLogin() ? 'current-password' : 'new-password'"
          />
          @if (invalid('password')) {
            <small class="err">
              {{ isLogin() ? 'Enter your password.' : 'Use at least 8 characters.' }}
            </small>
          }
        </div>

        @if (error()) {
          <div class="alert" role="alert">{{ error() }}</div>
        }

        <button type="submit" class="btn btn-primary btn-block" [disabled]="loading()">
          {{ loading() ? 'Please wait…' : isLogin() ? 'Log in' : 'Create account' }}
        </button>
      </form>

      <p class="muted center">
        @if (isLogin()) {
          New here? <a routerLink="/register">Create an account</a>
        } @else {
          Already registered? <a routerLink="/login">Log in</a>
        }
      </p>
    </section>
  `,
})
export class AuthPage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Comes from the route's `data: { mode: ... }` thanks to withComponentInputBinding(). */
  readonly mode = input<'login' | 'register'>('login');
  protected readonly isLogin = computed(() => this.mode() === 'login');

  protected readonly loading = signal(false);
  protected readonly error = signal('');

  protected readonly form = this.fb.nonNullable.group({
    name: [''],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  ngOnInit(): void {
    if (!this.isLogin()) {
      this.form.controls.name.addValidators([Validators.required, Validators.minLength(2)]);
      this.form.controls.password.addValidators(Validators.minLength(8));
    }
  }

  protected invalid(control: 'name' | 'email' | 'password'): boolean {
    const c = this.form.controls[control];
    return c.invalid && (c.touched || c.dirty);
  }

  protected submit(): void {
    this.error.set('');
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { name, email, password } = this.form.getRawValue();
    this.loading.set(true);

    const request$ = this.isLogin()
      ? this.auth.login(email, password)
      : this.auth.register(name.trim(), email, password);

    request$.subscribe({
      next: () => this.router.navigateByUrl('/'),
      error: (err) => {
        this.error.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }
}
