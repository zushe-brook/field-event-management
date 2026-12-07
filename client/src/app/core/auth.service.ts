import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { LoginResponse } from './models';

/** Holds the access token in memory only: a page reload means a new login (refresh tokens are design only). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<LoginResponse | null>(null);

  token(): string | null { return this.session()?.accessToken ?? null; }
  role(): string | null { return this.session()?.role ?? null; }

  login(userName: string, password: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>('/api/auth/login', { userName, password })
      .pipe(tap(response => this.session.set(response)));
  }
}
