import { Component, OnInit, effect, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { AuthService } from './core/auth/auth.service';
import { HealthService } from './core/services/health.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, MatIconModule],
  template: `
    @if (health.visible()) {
    <div class="server-status" [class.degraded]="health.state() === 'degraded'" role="status" aria-live="polite">
      <mat-icon>{{ health.state() === 'degraded' ? 'storage' : 'cloud_off' }}</mat-icon>
      <div class="server-status-copy">
        <strong>{{ health.title() }}</strong>
        <span>{{ health.message() }}</span>
      </div>
      <button type="button" class="server-status-retry" (click)="health.check()" [disabled]="health.checking()">
        {{ health.checking() ? 'Checking…' : 'Check again' }}
      </button>
    </div>
    }
    <router-outlet></router-outlet>
  `
})
export class AppComponent implements OnInit {
  private readonly authService = inject(AuthService);
  readonly health = inject(HealthService);

  constructor() {
    effect(() => {
      if (typeof document === 'undefined') return;
      document.body.classList.toggle('server-down', this.health.visible());
    });
  }

  ngOnInit(): void {
    void this.authService.restoreSession();
    this.health.start();
  }
}
