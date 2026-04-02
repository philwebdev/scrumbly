import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class HttpLoaderService {
  private readonly _pending = signal(0);
  readonly isLoading = this._pending.asReadonly();

  start() {
    this._pending.set(this._pending() + 1);
  }

  stop() {
    this._pending.set(Math.max(0, this._pending() - 1));
  }
}

