import { Injectable, computed, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { tap } from 'rxjs/operators';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly tokenKey = 'scrumbly.accessToken';
  private readonly accessTokenSig = signal<string | null>(localStorage.getItem(this.tokenKey));
  private readonly mustChangePasswordSig = signal<boolean>(localStorage.getItem('scrumbly.mustChangePassword') === 'true');

  readonly accessToken = this.accessTokenSig.asReadonly();
  readonly isAuthenticated = computed(() => !!this.accessTokenSig());
  readonly mustChangePassword = this.mustChangePasswordSig.asReadonly();
  readonly username = computed(() => {
    const token = this.accessTokenSig();
    if (!token) return null;
    try {
      const [, payload] = token.split('.');
      if (!payload) return null;
      const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
      const claims = JSON.parse(json) as any;
      return (
        claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name'] ??
        claims['name'] ??
        null
      ) as string | null;
    } catch {
      return null;
    }
  });

  /** Subject (user id) from JWT; used for self-assign and permission checks. */
  readonly userId = computed(() => {
    const token = this.accessTokenSig();
    if (!token) return null;
    try {
      const [, payload] = token.split('.');
      if (!payload) return null;
      const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
      const claims = JSON.parse(json) as any;
      return (
        (claims['sub'] as string | undefined) ??
        (claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'] as string | undefined) ??
        null
      );
    } catch {
      return null;
    }
  });

  constructor(private readonly http: HttpClient) {}

  login(username: string, password: string) {
    return this.http
      .post<{ accessToken: string; mustChangePassword: boolean }>('/api/auth/login', { username, password })
      .pipe(
        tap((res) => {
          localStorage.setItem(this.tokenKey, res.accessToken);
          this.accessTokenSig.set(res.accessToken);
          localStorage.setItem('scrumbly.mustChangePassword', String(!!res.mustChangePassword));
          this.mustChangePasswordSig.set(!!res.mustChangePassword);
        })
      );
  }

  changePassword(currentPassword: string, newPassword: string) {
    return this.http.post('/api/auth/change-password', { currentPassword, newPassword }).pipe(
      tap(() => {
        localStorage.setItem('scrumbly.mustChangePassword', 'false');
        this.mustChangePasswordSig.set(false);
      })
    );
  }

  logout() {
    localStorage.removeItem(this.tokenKey);
    this.accessTokenSig.set(null);
    localStorage.removeItem('scrumbly.mustChangePassword');
    this.mustChangePasswordSig.set(false);
  }
}

