import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { validateConfirmPassword, validateEmail, validateFullName, validatePassword } from '../../core/auth/auth-rules';
import { AuthService } from '../../core/auth/auth.service';
import { ApiError } from '../../core/http/api-error';
import { FieldError } from '../../shared/ui/field-error';
import { bannerFor, messageFor, rule } from './form-helpers';

@Component({
  selector: 'app-register-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  templateUrl: './register.page.html',
})
export class RegisterPage {
  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly form = this.fb.group({
    fullName: this.fb.control('', rule(validateFullName)),
    email: this.fb.control('', rule(validateEmail)),
    password: this.fb.control('', rule(validatePassword)),
    confirmPassword: this.fb.control(''),
  });

  readonly submitting = signal(false);
  readonly submitted = signal(false);
  readonly banner = signal<string | null>(null);
  readonly serverFields = signal<Record<string, string>>({});

  constructor() {
    const confirm = this.form.controls.confirmPassword;
    confirm.setValidators(rule((v) => validateConfirmPassword(v, this.form.controls.password.value)));
    // The match check depends on the password field too.
    this.form.controls.password.valueChanges.subscribe(() => confirm.updateValueAndValidity());
  }

  error(name: 'fullName' | 'email' | 'password' | 'confirmPassword'): string | null {
    return messageFor(this.form.controls[name], this.serverFields(), name, this.submitted());
  }

  clearServerError(name: string): void {
    if (this.serverFields()[name]) this.serverFields.update(({ [name]: _, ...rest }) => rest);
  }

  async submit(): Promise<void> {
    if (this.submitting()) return; // no double submit (AUTH-FR-38)
    this.submitted.set(true);
    this.banner.set(null);
    if (this.form.invalid) return;

    this.submitting.set(true);
    try {
      await this.auth.register(this.form.getRawValue());
      await this.router.navigateByUrl('/dashboard');
    } catch (e) {
      const err = e as ApiError;
      this.serverFields.set(err.fields);
      // Field errors are shown inline; anything else goes in the banner. Input is kept.
      if (Object.keys(err.fields).length === 0) this.banner.set(bannerFor(err));
      this.submitting.set(false);
    }
  }
}
