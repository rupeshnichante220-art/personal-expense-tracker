import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { LoginPage } from './login.page';

describe('LoginPage', () => {
  let fixture: ComponentFixture<LoginPage>;
  let el: HTMLElement;
  let login: ReturnType<typeof vi.fn>;
  let navigate: ReturnType<typeof vi.spyOn>;

  const type = (id: string, value: string) => {
    const input = el.querySelector<HTMLInputElement>('#' + id)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const submit = async () => {
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();
    fixture.detectChanges();
  };

  beforeEach(async () => {
    login = vi.fn().mockResolvedValue(undefined);
    await TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [provideRouter([]), { provide: AuthService, useValue: { login } }],
    }).compileComponents();
    navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(LoginPage);
    el = fixture.nativeElement;
    fixture.detectChanges();
  });

  it('has no forgot-password link', () => {
    expect(el.textContent!.toLowerCase()).not.toContain('forgot');
    expect(el.querySelector('a[href*="forgot"]')).toBeNull();
  });

  it('requires email and password', async () => {
    await submit();
    expect(login).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Email is required.');
    expect(el.textContent).toContain('Password is required.');
  });

  it('sends the password exactly as typed (not trimmed) and goes to the dashboard', async () => {
    type('email', 'ann@example.com');
    type('password', ' pass 1 ');
    await submit();
    expect(login).toHaveBeenCalledWith({ email: 'ann@example.com', password: ' pass 1 ' });
    expect(navigate).toHaveBeenCalledWith('/dashboard');
  });

  it('shows the generic credentials message and keeps the input', async () => {
    login.mockRejectedValue(new ApiError(401, 'INVALID_CREDENTIALS', 'Email or password is incorrect.'));
    type('email', 'ann@example.com');
    type('password', 'wrong');
    await submit();
    expect(el.querySelector('[data-testid="banner"]')!.textContent).toContain('Email or password is incorrect.');
    expect(el.querySelector<HTMLInputElement>('#email')!.value).toBe('ann@example.com');
    expect(el.querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(false);
  });

  it('shows the session-ended notice when sent here with that reason', () => {
    fixture.componentRef.setInput('reason', 'session-ended');
    fixture.detectChanges();
    expect(el.querySelector('[data-testid="session-ended"]')!.textContent).toContain('Your session has ended. Please log in again.');
  });

  it('shows no notice by default', () => expect(el.querySelector('[data-testid="session-ended"]')).toBeNull());
});
