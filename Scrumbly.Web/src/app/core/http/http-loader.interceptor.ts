import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs/operators';
import { HttpLoaderService } from './http-loader.service';

export const httpLoaderInterceptor: HttpInterceptorFn = (req, next) => {
  const loader = inject(HttpLoaderService);

  // avoid loader for static assets
  if (req.url.includes('/assets/')) return next(req);

  loader.start();
  return next(req).pipe(finalize(() => loader.stop()));
};

