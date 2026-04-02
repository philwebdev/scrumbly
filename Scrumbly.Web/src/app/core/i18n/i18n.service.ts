import { Injectable, inject, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';

const STORAGE_KEY = 'lang';
const DEFAULT_LANG = 'en';
const SUPPORTED = ['it', 'en'] as const;
export type AppLang = (typeof SUPPORTED)[number];

@Injectable({ providedIn: 'root' })
export class I18nService {
  private readonly translate = inject(TranslateService);

  readonly lang = signal<AppLang>(DEFAULT_LANG);

  init() {
    const saved = (localStorage.getItem(STORAGE_KEY) as AppLang | null) ?? null;
    const initial = (saved && SUPPORTED.includes(saved)) ? saved : DEFAULT_LANG;

    this.translate.addLangs([...SUPPORTED]);
    this.translate.setDefaultLang(DEFAULT_LANG);
    this.setLang(initial);
  }

  setLang(lang: AppLang) {
    this.lang.set(lang);
    localStorage.setItem(STORAGE_KEY, lang);
    this.translate.use(lang);
  }
}

