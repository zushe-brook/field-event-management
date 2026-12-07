import { CanActivateFn } from '@angular/router';

export const roleGuard = (_role: string): CanActivateFn => () => true;
