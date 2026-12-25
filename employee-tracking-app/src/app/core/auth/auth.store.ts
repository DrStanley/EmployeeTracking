import { computed } from '@angular/core';
import { signalStore, withState, withComputed, withMethods, patchState } from '@ngrx/signals';
import { AuthState, CurrentUser, decodeToken, mapDecodedToUser } from '../models/auth.models';

function displayName(value: string | null | undefined): string | null {
  const name = value?.trim() ?? '';
  if (!name || name.includes('@')) return null;
  return name;
}

const AUTH_STATE: AuthState = {
  user: null,
  accessToken: null,
  refreshToken: null,
  isLoading: false,
  error: null,
  accountStatus: 'Active',
  suspendedUntil: null
};

export const AuthStore = signalStore(
  { providedIn: 'root' },
  withState(AUTH_STATE),

  withComputed((store) => ({
    isAuthenticated: computed(() => {
      const token = store.accessToken();
      if (!token) return false;
      try {
        const decoded = decodeToken(token);
        return decoded.exp * 1000 > Date.now();
      } catch {
        return false;
      }
    }),
    isEmployee: computed(() => store.user()?.roles.includes('Employee') ?? false),
    isManager:  computed(() => store.user()?.roles.includes('Manager') ?? false),
    isAdmin:    computed(() => store.user()?.roles.includes('Admin') ?? false),
    isSuperAdmin: computed(() => store.user()?.roles.includes('SuperAdmin') ?? false),
    homePath: computed(() => store.user()?.roles.includes('SuperAdmin') ? '/companies' : '/dashboard'),
    primaryRole: computed(() => {
      const roles = store.user()?.roles ?? [];
      if (roles.includes('SuperAdmin')) return 'SuperAdmin';
      if (roles.includes('Admin'))   return 'Admin';
      if (roles.includes('Manager')) return 'Manager';
      return 'Employee';
    }),
    firstName: computed(() => {
      const full = (store.user()?.fullName ?? '').trim();
      if (!full || full.includes('@')) return '';
      return full.split(' ')[0];
    })
  })),

  withMethods((store) => ({
    setTokens(accessToken: string, refreshToken: string, fullName?: string): void {
      try {
        const decoded = decodeToken(accessToken);
        const user: CurrentUser = mapDecodedToUser(decoded);
        const name = displayName(fullName) ?? displayName(user.fullName);
        if (name) {
          user.fullName = name;
          localStorage.setItem('displayName', name);
        }
        localStorage.setItem('accessToken', accessToken);
        localStorage.setItem('refreshToken', refreshToken);
        patchState(store, { user, accessToken, refreshToken, error: null });
      } catch {
        patchState(store, { error: 'Failed to decode token' });
      }
    },

    setLoading(isLoading: boolean): void {
      patchState(store, { isLoading });
    },

    setError(error: string | null): void {
      patchState(store, { error, isLoading: false });
    },

    setAccountStatus(accountStatus: string, suspendedUntil?: string | null): void {
      const status = accountStatus === 'Suspended' || accountStatus === 'Deleted' ? accountStatus : 'Active';
      const until = status === 'Suspended' ? (suspendedUntil ?? null) : null;
      localStorage.setItem('accountStatus', status);
      if (until) localStorage.setItem('suspendedUntil', until);
      else localStorage.removeItem('suspendedUntil');
      patchState(store, { accountStatus: status, suspendedUntil: until });
    },

    updateAccessToken(accessToken: string): void {
      try {
        const decoded = decodeToken(accessToken);
        const user = mapDecodedToUser(decoded);
        const name = displayName(localStorage.getItem('displayName')) ?? displayName(user.fullName);
        if (name) user.fullName = name;
        localStorage.setItem('accessToken', accessToken);
        patchState(store, { accessToken, user });
      } catch { /* ignore */ }
    },

    clearAuth(): void {
      localStorage.removeItem('accessToken');
      localStorage.removeItem('displayName');
      localStorage.removeItem('accountStatus');
      localStorage.removeItem('suspendedUntil');
      localStorage.removeItem('refreshToken');
      sessionStorage.removeItem('accessToken');
      sessionStorage.removeItem('displayName');
      sessionStorage.removeItem('accountStatus');
      sessionStorage.removeItem('suspendedUntil');
      patchState(store, { ...AUTH_STATE });
    },

    setDisplayName(fullName: string): void {
      const name = displayName(fullName);
      if (!name) return;
      localStorage.setItem('displayName', name);
      const user = store.user();
      if (user) patchState(store, { user: { ...user, fullName: name } });
    },

    restoreSession(): void {
      const accessToken  = localStorage.getItem('accessToken') || sessionStorage.getItem('accessToken');
      const refreshToken = localStorage.getItem('refreshToken');
      if (!refreshToken) return;

      const saved = localStorage.getItem('accountStatus') || sessionStorage.getItem('accountStatus');
      const accountStatus = saved === 'Suspended' || saved === 'Deleted' ? saved : 'Active';
      const suspendedUntil = accountStatus === 'Suspended'
        ? (localStorage.getItem('suspendedUntil') || sessionStorage.getItem('suspendedUntil'))
        : null;

      if (!accessToken) {
        patchState(store, { refreshToken, accountStatus, suspendedUntil });
        return;
      }

      try {
        const decoded = decodeToken(accessToken);
        const user = mapDecodedToUser(decoded);
        const name = displayName(localStorage.getItem('displayName') || sessionStorage.getItem('displayName'))
          ?? displayName(user.fullName);
        if (name) user.fullName = name;
        localStorage.setItem('accessToken', accessToken);
        localStorage.setItem('refreshToken', refreshToken);
        patchState(store, { user, accessToken, refreshToken, accountStatus, suspendedUntil });
      } catch {
        localStorage.removeItem('accessToken');
        localStorage.removeItem('refreshToken');
      }
    }
  }))
);
