import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { Login } from './login';

describe('Login', () => {
  afterEach(() => vi.restoreAllMocks());

  async function render(login: AuthService['login']) {
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [provideRouter([]), { provide: AuthService, useValue: { login } }],
    });
    const fixture = TestBed.createComponent(Login);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const type = (name: string, value: string) => {
      const input = el.querySelector(`input[name="${name}"]`) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    type('userName', 'dispatcher');
    type('password', 'secret');
    (el.querySelector('button') as HTMLButtonElement).click();
    await fixture.whenStable();
    return el;
  }

  it('logs in and opens the area of the user role', async () => {
    const login = vi.fn(() => of({ accessToken: 't', expiresAt: '', role: 'Dispatcher' as const }));
    const navigate = vi.spyOn(Router.prototype, 'navigateByUrl').mockResolvedValue(true);

    await render(login);

    expect(login).toHaveBeenCalledWith('dispatcher', 'secret');
    expect(navigate).toHaveBeenCalledWith('/dispatcher');
  });

  it('shows an error when the credentials are wrong', async () => {
    const el = await render(() => throwError(() => new Error('401')));

    expect(el.textContent).toContain('Wrong user name or password');
  });
});
