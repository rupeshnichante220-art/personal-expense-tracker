import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { SESSION_ENDED_REASON } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { FieldError } from '../../shared/ui/field-error';
import { bannerFor, messageFor, rule } from './form-helpers';

export const SESSION_ENDED_MESSAGE = 'Your session has ended. Please log in again.';

const requiredEmail = rule((v) => (v.trim() ? null : 'Email is required.'));
const requiredPassword = rule((v) => (v ? null : 'Password is required.')); // never trimmed

@Component({
  selector: 'app-login-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  templateUrl: './login.page.html',
})
export class LoginPage {
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  /** Bound from the `?reason=` query parameter (withComponentInputBinding). */
  readonly reason = input<string | undefined>();

  readonly form = this.fb.group({
    email: this.fb.control('', requiredEmail),
    password: this.fb.control('', requiredPassword),
  });

  readonly submitting = signal(false);
  readonly submitted = signal(false);
  readonly banner = signal<string | null>(null);

  get sessionEnded(): boolean {
    return this.reason() === SESSION_ENDED_REASON;
  }

  error(name: 'email' | 'password'): string | null {
    return messageFor(this.form.controls[name], {}, name, this.submitted());
  }

  async submit(): Promise<void> {
    if (this.submitting()) return;
    this.submitted.set(true);
    this.banner.set(null);
    if (this.form.invalid) return;

    this.submitting.set(true);
    try {
      await this.auth.login(this.form.getRawValue());
      await this.router.navigateByUrl('/dashboard');
    } catch (e) {
      this.banner.set(bannerFor(e as ApiError)); // generic "Email or password is incorrect." comes from the server
      this.submitting.set(false);
    }
  }
}
