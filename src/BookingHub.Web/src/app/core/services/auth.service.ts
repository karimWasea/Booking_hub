import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';

export interface AuthUser {
  username: string;
  email: string | null;
  roles: string[];
  tenantId: string | null;
  expiresAtMs: number;
}

interface LoginResponse {
  accessToken: string;
  expiresIn: number;
  tokenType: string;
}

const STORAGE_KEY = 'bookinghub.auth.token';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly _token = signal<string | null>(this.loadValidToken());
  private readonly _user = signal<AuthUser | null>(this.parseUserFromToken(this._token()));

  readonly token = this._token.asReadonly();
  readonly user = this._user.asReadonly();
  readonly isAuthenticated = computed(() => {
    const u = this._user();
    return u !== null && u.expiresAtMs > Date.now();
  });
  readonly roles = computed(() => this._user()?.roles ?? []);
  readonly isPlatformAdmin = computed(() => this.roles().includes('platform-admin'));
  readonly isTenantAdmin = computed(
    () => this.roles().includes('tenant-admin') || this.isPlatformAdmin(),
  );

  login(username: string, password: string): Observable<LoginResponse> {
    return this.http
      .post<LoginResponse>('/api/auth/login', { username: username.trim(), password })
      .pipe(
        tap((resp) => {
          this.setToken(resp.accessToken);
        }),
      );
  }

  logout(): void {
    this._token.set(null);
    this._user.set(null);
    try {
      sessionStorage.removeItem(STORAGE_KEY);
    } catch {
      // Ignore storage errors in restricted environments.
    }
    void this.router.navigate(['/']);
  }

  private setToken(token: string): void {
    const parsed = this.parseUserFromToken(token);
    this._token.set(token);
    this._user.set(parsed);
    try {
      sessionStorage.setItem(STORAGE_KEY, token);
    } catch {
      // Ignore storage errors.
    }
  }

  private loadValidToken(): string | null {
    try {
      const saved = sessionStorage.getItem(STORAGE_KEY);
      if (!saved) {
        return null;
      }
      const parsed = this.parseUserFromToken(saved);
      if (!parsed || parsed.expiresAtMs <= Date.now()) {
        sessionStorage.removeItem(STORAGE_KEY);
        return null;
      }
      return saved;
    } catch {
      return null;
    }
  }

  private parseUserFromToken(token: string | null): AuthUser | null {
    if (!token) {
      return null;
    }

    try {
      const parts = token.split('.');
      if (parts.length < 2) {
        return null;
      }

      const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
      const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
      const json = atob(padded);
      const payload = JSON.parse(json) as {
        preferred_username?: string;
        email?: string;
        tenant_id?: string;
        exp?: number;
        realm_access?: { roles?: string[] };
      };

      const roles = Array.isArray(payload.realm_access?.roles)
        ? payload.realm_access!.roles.filter((r): r is string => typeof r === 'string')
        : [];

      return {
        username: payload.preferred_username ?? payload.email ?? 'user',
        email: payload.email ?? null,
        roles,
        tenantId: payload.tenant_id ?? null,
        expiresAtMs: (payload.exp ?? 0) * 1000,
      };
    } catch {
      return null;
    }
  }
}
