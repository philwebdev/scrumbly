import { Component, signal } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';

import { MessageService } from 'primeng/api';
import { APP_IMPORTS } from '../../shared/page-imports';
import { TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-change-password-page',
  standalone: true,
  imports: APP_IMPORTS,
  providers: [MessageService],
  templateUrl: './change-password-page.component.html',
})
export class ChangePasswordPageComponent {
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    currentPassword: ['', [Validators.required]],
    newPassword: ['', [Validators.required, Validators.minLength(8)]],
  });

  constructor(
    private readonly fb: FormBuilder,
    private readonly auth: AuthService,
    private readonly router: Router,
    private readonly messages: MessageService,
    private readonly translate: TranslateService
  ) {}

  submit() {
    if (this.form.invalid || this.loading()) return;

    this.error.set(null);
    this.loading.set(true);
    const { currentPassword, newPassword } = this.form.getRawValue();
    this.auth.changePassword(currentPassword, newPassword).subscribe({
      next: async () => {
        this.loading.set(false);
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.saved'),
          detail: this.translate.instant('changePassword.saved'),
        });
        await this.router.navigateByUrl('/workspaces');
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('changePassword.failed'));
      },
    });
  }
}

