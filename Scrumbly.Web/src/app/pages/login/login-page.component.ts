import { Component, signal } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { APP_IMPORTS } from '../../shared/page-imports';
import { TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-login-page',
  standalone: true,
  imports: APP_IMPORTS,
  templateUrl: './login-page.component.html',
  styles: [
    `
      .logo {
        width: 44px;
        height: 44px;
        border-radius: 14px;
        object-fit: cover;
        box-shadow: 0 14px 40px rgba(0, 0, 0, 0.45);
      }
      code {
        color: var(--primary-color);
      }
    `,
  ],
})
export class LoginPageComponent {
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    username: ['', [Validators.required]],
    password: ['', [Validators.required]],
  });

  constructor(
    private readonly fb: FormBuilder,
    private readonly auth: AuthService,
    private readonly translate: TranslateService,
    private readonly router: Router
  ) {}

  onSubmit() {
    if (this.form.invalid || this.loading()) return;

    this.error.set(null);
    this.loading.set(true);

    const { username, password } = this.form.getRawValue();
    this.auth.login(username, password).subscribe({
      next: async () => {
        this.loading.set(false);
        if (this.auth.mustChangePassword()) {
          await this.router.navigateByUrl('/change-password');
          return;
        }
        await this.router.navigateByUrl('/workspaces');
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('errors.invalidCredentials'));
      },
    });
  }
}

