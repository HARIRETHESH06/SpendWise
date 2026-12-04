import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ApiService } from './core/api.service';
import { AuthService } from './core/auth.service';
import { AiMode } from './core/models';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
})
export class App implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);

  /** "gemini" = real AI, "demo" = built-in offline AI, null = API unreachable / not loaded yet. */
  protected readonly aiMode = signal<AiMode | null>(null);

  ngOnInit(): void {
    this.api.systemInfo().subscribe({
      next: (info) => this.aiMode.set(info.aiMode),
      error: () => this.aiMode.set(null),
    });
  }
}
