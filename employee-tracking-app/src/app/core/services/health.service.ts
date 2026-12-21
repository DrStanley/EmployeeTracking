import { Injectable, OnDestroy, computed, inject, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { environment } from '../../../environments/environment';

export type HealthState = 'unknown' | 'ok' | 'down' | 'degraded';

interface HealthResponse {
  status: string;
  api: string;
  database: string;
  checkedAt: string;
}

@Injectable({ providedIn: 'root' })
export class HealthService implements OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiUrl}/health`;
  private timer?: ReturnType<typeof setInterval>;
  private started = false;

  readonly state = signal<HealthState>('unknown');
  readonly checking = signal(false);

  readonly visible = computed(() => this.state() === 'down' || this.state() === 'degraded');

  readonly title = computed(() =>
    this.state() === 'degraded' ? 'Database unavailable' : 'Server unavailable'
  );

  readonly message = computed(() =>
    this.state() === 'degraded'
      ? 'The server is running, but it cannot connect to the database. Saving and loading data will fail until that connection is restored.'
      : 'The server is not responding. EmpTrack cannot sign in, clock time, or load records until it is back.'
  );

  start(): void {
    if (this.started || typeof window === 'undefined') return;
    this.started = true;
    this.check();
    this.timer = setInterval(() => this.check(), 15000);
    window.addEventListener('online', this.onOnline);
    window.addEventListener('offline', this.onOffline);
    document.addEventListener('visibilitychange', this.onVisible);
  }

  check(): void {
    if (typeof navigator !== 'undefined' && navigator.onLine === false) {
      this.state.set('down');
      return;
    }

    this.checking.set(true);
    this.http.get<HealthResponse>(this.url).subscribe({
      next: result => {
        this.checking.set(false);
        this.state.set(result.database === 'ok' && result.api === 'ok' ? 'ok' : 'degraded');
      },
      error: (error: HttpErrorResponse) => {
        this.checking.set(false);
        this.state.set(error.status === 503 ? 'degraded' : 'down');
      }
    });
  }

  ngOnDestroy(): void {
    if (this.timer) clearInterval(this.timer);
    if (typeof window === 'undefined') return;
    window.removeEventListener('online', this.onOnline);
    window.removeEventListener('offline', this.onOffline);
    document.removeEventListener('visibilitychange', this.onVisible);
  }

  private readonly onOnline = () => this.check();
  private readonly onOffline = () => this.state.set('down');
  private readonly onVisible = () => {
    if (document.visibilityState === 'visible') this.check();
  };
}
