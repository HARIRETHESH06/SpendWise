import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { errorMessage } from '../../core/helpers';
import { Profile } from '../../core/models';

@Component({
  selector: 'app-profile-page',
  imports: [ReactiveFormsModule, DatePipe],
  template: `
    <header class="page-head">
      <p class="eyebrow">Account</p>
      <h1>Your profile</h1>
    </header>

    @if (loading()) {
      <p class="muted">Loading your profile…</p>
    } @else if (loadError()) {
      <div class="alert" role="alert">{{ loadError() }}</div>
    } @else if (profile(); as p) {
      <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <div class="field">
          <label for="email">Email</label>
          <input id="email" type="email" [value]="p.email" disabled />
          <small class="muted">Your email is your login and cannot be changed here. Member since {{ p.createdAt | date: 'd MMM y' }}.</small>
        </div>

        <div class="field">
          <label for="name">Name</label>
          <input id="name" type="text" formControlName="name" autocomplete="name" />
          @if (invalid('name')) {
            <small class="err">Please enter your name (at least 2 characters).</small>
          }
        </div>

        <h2 class="section-title">Change password</h2>
        <p class="muted">Leave these empty to keep your current password.</p>

        <div class="field">
          <label for="current">Current password</label>
          <input id="current" type="password" formControlName="currentPassword" autocomplete="current-password" />
          @if (passwordError()) {
            <small class="err">{{ passwordError() }}</small>
          }
        </div>

        <div class="field">
          <label for="new">New password</label>
          <input id="new" type="password" formControlName="newPassword" autocomplete="new-password" />
          @if (form.controls.newPassword.value && form.controls.newPassword.value.length < 8) {
            <small class="err">Use at least 8 characters.</small>
          }
        </div>

        @if (error()) {
          <div class="alert" role="alert">{{ error() }}</div>
        }
        @if (saved()) {
          <div class="success" role="status">{{ saved() }}</div>
        }

        <button type="submit" class="btn btn-primary" [disabled]="saving()">
          {{ saving() ? 'Saving…' : 'Save changes' }}
        </button>
      </form>
    }
  `,
})
export class ProfilePage implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  protected readonly profile = signal<Profile | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal('');
  protected readonly saving = signal(false);
  protected readonly error = signal('');
  protected readonly saved = signal('');
  protected readonly passwordError = signal('');

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
    currentPassword: [''],
    newPassword: [''],
  });

  ngOnInit(): void {
    this.api.getProfile().subscribe({
      next: (p) => {
        this.profile.set(p);
        this.form.controls.name.setValue(p.name);
        this.loading.set(false);
      },
      error: (err) => {
        this.loadError.set(errorMessage(err));
        this.loading.set(false);
      },
    });
  }

  protected invalid(control: 'name'): boolean {
    const c = this.form.controls[control];
    return c.invalid && (c.touched || c.dirty);
  }

  protected save(): void {
    this.error.set('');
    this.saved.set('');
    this.passwordError.set('');

    const { name, currentPassword, newPassword } = this.form.getRawValue();

    if (this.form.controls.name.invalid) {
      this.form.controls.name.markAsTouched();
      return;
    }

    const changingPassword = newPassword.length > 0;
    if (changingPassword && newPassword.length < 8) return;
    if (changingPassword && currentPassword.length === 0) {
      this.passwordError.set('Enter your current password to set a new one.');
      return;
    }

    this.saving.set(true);
    this.api
      .updateProfile({
        name: name.trim(),
        ...(changingPassword ? { currentPassword, newPassword } : {}),
      })
      .subscribe({
        next: (res) => {
          // The API returns a fresh token because the name is stored inside it.
          this.auth.setSession(res);
          this.profile.update((p) => (p ? { ...p, name: res.name } : p));
          this.form.patchValue({ name: res.name, currentPassword: '', newPassword: '' });
          this.saved.set(changingPassword ? 'Profile and password updated.' : 'Profile updated.');
          this.saving.set(false);
        },
        error: (err) => {
          this.error.set(errorMessage(err));
          this.saving.set(false);
        },
      });
  }
}
