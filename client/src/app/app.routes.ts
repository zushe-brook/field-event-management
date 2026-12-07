import { Routes } from '@angular/router';
import { roleGuard } from './core/role.guard';
import { Login } from './login/login';

export const routes: Routes = [
  { path: 'login', component: Login },
  {
    path: 'dispatcher',
    canActivate: [roleGuard('Dispatcher')],
    loadComponent: () => import('./dispatcher/dispatcher').then(m => m.Dispatcher),
  },
  {
    path: 'technician',
    canActivate: [roleGuard('Technician')],
    loadComponent: () => import('./technician/technician').then(m => m.Technician),
  },
  { path: '**', redirectTo: 'login' },
];
