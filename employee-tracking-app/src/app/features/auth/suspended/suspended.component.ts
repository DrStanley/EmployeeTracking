import { Component, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { AuthStore } from '../../../core/auth/auth.store';

@Component({
  selector: 'app-suspended',
  standalone: true,
  imports: [DatePipe],
  templateUrl: './suspended.component.html',
  styleUrl: '../login/login.component.scss'
})
export class SuspendedComponent {
  private readonly auth = inject(AuthService);
  private readonly store = inject(AuthStore);
  private readonly router = inject(Router);

  readonly until = this.store.suspendedUntil;

  async checkAgain(): Promise<void> {
    const accessToken = this.store.accessToken();
    const refreshToken = this.store.refreshToken();
    if (!refreshToken) {
      this.auth.logout();
      return;
    }
    try {
      const res = await firstValueFrom(this.auth.refresh({
        accessToken: accessToken ?? '',
        refreshToken
      }));
      if (res.accountStatus !== 'Suspended')
        await this.router.navigateByUrl(this.store.homePath());
    } catch {
      this.auth.logout();
    }
  }

  signOut(): void {
    this.auth.logout();
  }
}
