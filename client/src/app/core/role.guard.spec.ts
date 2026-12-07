import { TestBed } from '@angular/core/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { AuthService } from './auth.service';
import { roleGuard } from './role.guard';

describe('roleGuard', () => {
  function run(role: string | null) {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: AuthService, useValue: { role: () => role } }],
    });
    return TestBed.runInInjectionContext(() => roleGuard('Dispatcher')({} as never, {} as never));
  }

  it('lets a user with the role in', () => {
    expect(run('Dispatcher')).toBe(true);
  });

  it('sends anyone else to the login page', () => {
    const result = run('Technician');

    expect(result instanceof UrlTree).toBe(true);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/login');
  });
});
