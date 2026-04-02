import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth/auth.service';
import { HttpLoaderService } from '../core/http/http-loader.service';
import { I18nService, AppLang } from '../core/i18n/i18n.service';
import { TranslateService } from '@ngx-translate/core';
import { MenuItem } from 'primeng/api';
import { merge } from 'rxjs';

import { APP_IMPORTS } from '../shared/page-imports';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: APP_IMPORTS,
  templateUrl: './app-shell.component.html',
  styles: [
    `
      .content {
        max-width: 1440px;
        margin: 0 auto;
      }

      .logo {
        width: 36px;
        height: 36px;
        border-radius: 12px;
        object-fit: cover;
        box-shadow: 0 10px 30px rgba(0, 0, 0, 0.35);
      }

      .loader-bar {
        height: 4px;
        border-radius: 0;
      }
    `,
  ],
})
export class AppShellComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  readonly loader = inject(HttpLoaderService);
  readonly i18n = inject(I18nService);

  readonly langOptions = signal<{ label: string; value: AppLang }[]>([
    { label: 'IT', value: 'it' },
    { label: 'EN', value: 'en' },
  ]);

  readonly menuItems = signal<MenuItem[]>([]);
  readonly userMenuItems = signal<MenuItem[]>([]);

  constructor() {
    // rebuild once now and again when translations are loaded / language changes
    this.rebuildMenus();
    merge(this.translate.onLangChange, this.translate.onTranslationChange, this.translate.onDefaultLangChange).subscribe(() => {
      this.rebuildMenus();
    });
  }

  private rebuildMenus() {
    // ensure we also rebuild when language signal changes (dropdown uses i18n service)
    const _ = this.i18n.lang();

    this.menuItems.set([
      {
        label: this.translate.instant('app.workspaces'),
        icon: 'pi pi-briefcase',
        command: () => this.router.navigateByUrl('/workspaces'),
      },
    ]);

    this.userMenuItems.set([
      {
        label: this.auth.username() ?? '—',
        icon: 'pi pi-user',
        disabled: true,
      },
      { separator: true },
      {
        label: this.translate.instant('app.logout'),
        icon: 'pi pi-sign-out',
        command: () => this.logout(),
      },
    ]);

    this.langOptions.set([
      { label: this.translate.instant('app.language.it'), value: 'it' },
      { label: this.translate.instant('app.language.en'), value: 'en' },
    ]);
  }

  logout() {
    this.auth.logout();
    this.router.navigateByUrl('/login');
  }
}

