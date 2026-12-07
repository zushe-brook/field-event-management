import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthService } from './auth.service';
import { authInterceptor } from './auth.interceptor';

describe('Auth', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => http.verify());

  function logIn() {
    auth.login('dispatcher', 'secret').subscribe();
    const req = http.expectOne('/api/auth/login');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ userName: 'dispatcher', password: 'secret' });
    req.flush({ accessToken: 'jwt-1', expiresAt: '2026-12-07T10:15:00Z', role: 'Dispatcher' });
  }

  it('keeps the token and role after a successful login', () => {
    logIn();

    expect(auth.token()).toBe('jwt-1');
    expect(auth.role()).toBe('Dispatcher');
  });

  it('sends no Authorization header before login', () => {
    TestBed.inject(HttpClient).get('/api/events').subscribe();

    expect(http.expectOne('/api/events').request.headers.has('Authorization')).toBe(false);
  });

  it('adds the bearer token to API calls after login', () => {
    logIn();
    TestBed.inject(HttpClient).get('/api/events').subscribe();

    expect(http.expectOne('/api/events').request.headers.get('Authorization')).toBe('Bearer jwt-1');
  });
});
