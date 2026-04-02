import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';

// PrimeNG (common)
import { ButtonModule } from 'primeng/button';
import { CardModule } from 'primeng/card';
import { DividerModule } from 'primeng/divider';
import { ToastModule } from 'primeng/toast';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { DropdownModule } from 'primeng/dropdown';
import { MultiSelectModule } from 'primeng/multiselect';
import { ChipsModule } from 'primeng/chips';
import { TabViewModule } from 'primeng/tabview';
import { CheckboxModule } from 'primeng/checkbox';
import { InputTextareaModule } from 'primeng/inputtextarea';

// PrimeNG (feature-specific)
import { DialogModule } from 'primeng/dialog';
import { PasswordModule } from 'primeng/password';
import { ChipModule } from 'primeng/chip';
import { MenubarModule } from 'primeng/menubar';
import { ProgressBarModule } from 'primeng/progressbar';
import { SkeletonModule } from 'primeng/skeleton';
import { MenuModule } from 'primeng/menu';
import { InputSwitchModule } from 'primeng/inputswitch';

import { TranslateModule } from '@ngx-translate/core';

/**
 * Single shared imports bundle.
 * Goal: each component imports ONE constant and uses `imports: APP_IMPORTS`.
 */

export const APP_IMPORTS = [
  CommonModule,
  RouterModule,
  FormsModule,
  ReactiveFormsModule,
  CardModule,
  ButtonModule,
  InputTextModule,
  TableModule,
  SkeletonModule,
  ToastModule,
  DialogModule,
  TabViewModule,
  TagModule,
  DropdownModule,
  MultiSelectModule,
  ChipsModule,
  DividerModule,
  ChipModule,
  CheckboxModule,
  InputTextareaModule,
  PasswordModule,
  MenubarModule,
  MenuModule,
  ProgressBarModule,
  InputSwitchModule,
  TranslateModule,
] as any[];

