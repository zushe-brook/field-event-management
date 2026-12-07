import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Client-side convenience only: the server enforces roles on every call. */
export const roleGuard = (role: string): CanActivateFn => () =>
  inject(AuthService).role() === role || inject(Router).parseUrl('/login');
