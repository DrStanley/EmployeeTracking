import { computed } from '@angular/core';
import { signalStore, withState, withComputed, withMethods, patchState } from '@ngrx/signals';
import { AuthState, CurrentUser, decodeToken, mapDecodedToUser } from '../models/auth.models';

function displayName(value: string | null | undefined): string | null {
  const name = value?.trim() ?? '';
  if (!name || name.includes('@')) return null;
  return name;
}

function read(key: string): string | null {
  return sessionStorage.getItem(key) || localStorage.getItem(key);
}

function write(key: string, value: string): void {
  sessionStorage.setItem(key, value);
  localStorage.removeItem(key);
}

function clearKeys(): void {
  for (const key of ['accessToken', 'refreshToken', 'displayName', 'accountStatus', 'suspendedUntil']) {
    sessionStorage.removeItem(key);
    localStorage.removeItem(key);
  }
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
          write('displayName', name);
        }
        write('accessToken', accessToken);
        write('refreshToken', refreshToken);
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
      write('accountStatus', status);
      if (until) write('suspendedUntil', until);
      else {
        sessionStorage.removeItem('suspendedUntil');
        localStorage.removeItem('suspendedUntil');
      }
      patchState(store, { accountStatus: status, suspendedUntil: until });
    },

    updateAccessToken(accessToken: string): void {
      try {
        const decoded = decodeToken(accessToken);
        const user = mapDecodedToUser(decoded);
        const name = displayName(read('displayName')) ?? displayName(user.fullName);
        if (name) user.fullName = name;
        write('accessToken', accessToken);
        patchState(store, { accessToken, user });
      } catch { /* ignore */ }
    },

    clearAuth(): void {
      clearKeys();
      patchState(store, { ...AUTH_STATE });
    },

    setDisplayName(fullName: string): void {
      const name = displayName(fullName);
      if (!name) return;
      write('displayName', name);
      const user = store.user();
      if (user) patchState(store, { user: { ...user, fullName: name } });
    },

    restoreSession(): void {
      const accessToken  = read('accessToken');
      const refreshToken = read('refreshToken');
      if (!refreshToken) return;

      const saved = read('accountStatus');
      const accountStatus = saved === 'Suspended' || saved === 'Deleted' ? saved : 'Active';
      const suspendedUntil = accountStatus === 'Suspended' ? read('suspendedUntil') : null;

      if (!accessToken) {
        patchState(store, { refreshToken, accountStatus, suspendedUntil });
        return;
      }

      try {
        const decoded = decodeToken(accessToken);
        const user = mapDecodedToUser(decoded);
        const name = displayName(read('displayName')) ?? displayName(user.fullName);
        if (name) user.fullName = name;
        write('accessToken', accessToken);
        write('refreshToken', refreshToken);
        patchState(store, { user, accessToken, refreshToken, accountStatus, suspendedUntil });
      } catch {
        clearKeys();
      }
    }
  }))
);
