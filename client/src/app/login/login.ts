import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-login',
  template: `
    <h1>Sign in</h1>
    <form (submit)="$event.preventDefault(); submit()">
      <label>User name <input name="userName" autocomplete="username" (input)="userName.set(value($event))" /></label>
      <label>Password <input name="password" type="password" autocomplete="current-password" (input)="password.set(value($event))" /></label>
      <button type="submit">Sign in</button>
      @if (error()) { <p role="alert">{{ error() }}</p> }
    </form>
  `,
  styles: `form { display: grid; gap: 8px; max-width: 280px; } label { display: grid; }`,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly userName = signal('');
  protected readonly password = signal('');
  protected readonly error = signal('');

  protected value(e: Event): string {
    return (e.target as HTMLInputElement).value;
  }

  submit(): void {
    this.error.set('');
    this.auth.login(this.userName(), this.password()).subscribe({
      next: r => void this.router.navigateByUrl(r.role === 'Dispatcher' ? '/dispatcher' : '/technician'),
      error: () => this.error.set('Wrong user name or password'),
    });
  }
}
