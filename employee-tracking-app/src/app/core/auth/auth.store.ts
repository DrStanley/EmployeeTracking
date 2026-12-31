import { computed } from '@angular/core';
import { signalStore, withState, withComputed, withMethods, patchState } from '@ngrx/signals';
import {
  AuthState, CurrentUser, ImpersonationSession, decodeToken, mapDecodedToUser
} from '../models/auth.models';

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
  for (const key of ['accessToken', 'refreshToken', 'displayName', 'accountStatus', 'suspendedUntil', 'impersonation']) {
    sessionStorage.removeItem(key);
    localStorage.removeItem(key);
  }
}

function readImpersonation(): ImpersonationSession | null {
  const raw = read('impersonation');
  if (!raw) return null;
  try {
    return JSON.parse(raw) as ImpersonationSession;
  } catch {
    sessionStorage.removeItem('impersonation');
    return null;
  }
}

function impersonatedUser(session: ImpersonationSession): CurrentUser {
  return {
    userId: session.userId,
    email: session.email,
    fullName: session.fullName,
    employeeId: session.employeeId,
    companyId: session.companyId,
    roles: session.roles
  };
}

function effectiveUser(sessionUser: CurrentUser | null, impersonation: ImpersonationSession | null): CurrentUser | null {
  return impersonation ? impersonatedUser(impersonation) : sessionUser;
}

const AUTH_STATE: AuthState = {
  user: null,
  sessionUser: null,
  impersonation: null,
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
    isImpersonating: computed(() => store.impersonation() !== null),
    isEmployee: computed(() => store.user()?.roles.includes('Employee') ?? false),
    isManager:  computed(() => store.user()?.roles.includes('Manager') ?? false),
    isAdmin:    computed(() => store.user()?.roles.includes('Admin') ?? false),
    isSuperAdmin: computed(() =>
      (store.sessionUser()?.roles.includes('SuperAdmin') ?? false) && store.impersonation() === null),
    homePath: computed(() => {
      if (store.impersonation()) return '/dashboard';
      return store.sessionUser()?.roles.includes('SuperAdmin') ? '/companies' : '/dashboard';
    }),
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
        const sessionUser: CurrentUser = mapDecodedToUser(decoded);
        const name = displayName(fullName) ?? displayName(sessionUser.fullName);
        if (name) {
          sessionUser.fullName = name;
          write('displayName', name);
        }
        write('accessToken', accessToken);
        write('refreshToken', refreshToken);
        const impersonation = sessionUser.roles.includes('SuperAdmin') ? store.impersonation() ?? readImpersonation() : null;
        if (!impersonation) sessionStorage.removeItem('impersonation');
        patchState(store, {
          sessionUser,
          impersonation,
          user: effectiveUser(sessionUser, impersonation),
          accessToken,
          refreshToken,
          error: null
        });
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
        const sessionUser = mapDecodedToUser(decoded);
        const name = displayName(read('displayName')) ?? displayName(sessionUser.fullName);
        if (name) sessionUser.fullName = name;
        write('accessToken', accessToken);
        const impersonation = sessionUser.roles.includes('SuperAdmin') ? store.impersonation() : null;
        patchState(store, {
          accessToken,
          sessionUser,
          impersonation,
          user: effectiveUser(sessionUser, impersonation)
        });
      } catch { /* ignore */ }
    },

    startImpersonation(session: ImpersonationSession): void {
      write('impersonation', JSON.stringify(session));
      patchState(store, {
        impersonation: session,
        user: impersonatedUser(session)
      });
    },

    stopImpersonation(): void {
      sessionStorage.removeItem('impersonation');
      localStorage.removeItem('impersonation');
      const sessionUser = store.sessionUser();
      patchState(store, {
        impersonation: null,
        user: sessionUser
      });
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
      const impersonation = readImpersonation();

      if (!accessToken) {
        patchState(store, { refreshToken, accountStatus, suspendedUntil, impersonation });
        return;
      }

      try {
        const decoded = decodeToken(accessToken);
        const sessionUser = mapDecodedToUser(decoded);
        const name = displayName(read('displayName')) ?? displayName(sessionUser.fullName);
        if (name) sessionUser.fullName = name;
        write('accessToken', accessToken);
        write('refreshToken', refreshToken);
        const activeImpersonation = sessionUser.roles.includes('SuperAdmin') ? impersonation : null;
        if (!activeImpersonation) sessionStorage.removeItem('impersonation');
        patchState(store, {
          user: effectiveUser(sessionUser, activeImpersonation),
          sessionUser,
          impersonation: activeImpersonation,
          accessToken,
          refreshToken,
          accountStatus,
          suspendedUntil
        });
      } catch {
        clearKeys();
      }
    }
  }))
);
