import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { LoginResponse } from './models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  token(): string | null { throw new Error('Not implemented'); }
  role(): string | null { throw new Error('Not implemented'); }
  login(_userName: string, _password: string): Observable<LoginResponse> { throw new Error('Not implemented'); }
}
