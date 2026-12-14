import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { RegisterPage } from './register.page';

describe('RegisterPage', () => {
  let fixture: ComponentFixture<RegisterPage>;
  let el: HTMLElement;
  let register: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.spyOn>;

  const type = (id: string, value: string) => {
    const input = el.querySelector<HTMLInputElement>('#' + id)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new Event('blur'));
  };
  const fill = (over: Partial<Record<string, string>> = {}) => {
    const v = { fullName: 'Ann Lee', email: 'ann@example.com', password: 'abcdefg1', confirmPassword: 'abcdefg1', ...over };
    Object.entries(v).forEach(([k, val]) => type(k, val!));
  };
  const submit = async () => {
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  beforeEach(async () => {
    register = vi.fn().mockResolvedValue(undefined);
    await TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [provideRouter([]), { provide: AuthService, useValue: { register } }],
    }).compileComponents();
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(RegisterPage);
    el = fixture.nativeElement;
    fixture.detectChanges();
  });

  it('shows the no-recovery warning and labelled fields', () => {
    expect(el.querySelector('[data-testid="no-recovery-warning"]')!.textContent).toContain('cannot be recovered');
    for (const id of ['fullName', 'email', 'password', 'confirmPassword'])
      expect(el.querySelector(`label[for="${id}"]`)).not.toBeNull();
  });

  it('does not call the API and shows inline errors for an empty form', async () => {
    await submit();
    expect(register).not.toHaveBeenCalled();
    const alerts = [...el.querySelectorAll('[role="alert"]')].map((a) => a.textContent!.trim());
    expect(alerts).toContain('Full name is required.');
    expect(alerts).toContain('Email is required.');
    expect(alerts).toContain('Password is required.');
    expect(el.querySelector('#email')!.getAttribute('aria-invalid')).toBe('true');
  });

  it('reports a password mismatch', async () => {
    fill({ confirmPassword: 'different1' });
    await submit();
    expect(register).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Passwords do not match.');
  });

  it('re-validates the match when the password changes', () => {
    fill();
    type('password', 'abcdefg2');
    fixture.detectChanges();
    expect(el.textContent).toContain('Passwords do not match.');
  });

  it('submits valid data and goes to the dashboard', async () => {
    fill();
    await submit();
    expect(register).toHaveBeenCalledWith({ fullName: 'Ann Lee', email: 'ann@example.com', password: 'abcdefg1', confirmPassword: 'abcdefg1' });
    expect(navigate).toHaveBeenCalledWith('/dashboard');
  });

  it('ignores a second submit while the first is running', async () => {
    let finish!: () => void;
    register.mockReturnValue(new Promise<void>((r) => (finish = r)));
    fill();
    await submit();
    await submit();
    expect(register).toHaveBeenCalledTimes(1);
    expect(el.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(true);
    finish();
  });

  it('shows the server field error, keeps the input and re-enables the button', async () => {
    register.mockRejectedValue(new ApiError(409, 'EMAIL_ALREADY_REGISTERED', 'm', { email: 'This email is already registered.' }));
    fill();
    await submit();
    expect(el.textContent).toContain('This email is already registered.');
    expect(el.querySelector<HTMLInputElement>('#email')!.value).toBe('ann@example.com');
    expect(el.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('clears a server field error when the user edits that field', async () => {
    register.mockRejectedValue(new ApiError(409, 'X', 'm', { email: 'This email is already registered.' }));
    fill();
    await submit();
    type('email', 'other@example.com');
    fixture.detectChanges();
    expect(el.textContent).not.toContain('This email is already registered.');
  });

  it('shows a banner for errors that are not field errors (e.g. rate limit)', async () => {
    register.mockRejectedValue(new ApiError(429, 'RATE_LIMITED', 'Too many attempts. Try again later.'));
    fill();
    await submit();
    expect(el.querySelector('[data-testid="banner"]')!.textContent).toContain('Too many attempts. Try again later.');
  });

  it('shows the enable-cookies message for FORBIDDEN', async () => {
    register.mockRejectedValue(new ApiError(403, 'FORBIDDEN', 'Forbidden'));
    fill();
    await submit();
    expect(el.querySelector('[data-testid="banner"]')!.textContent).toContain('Enable cookies');
  });
});
