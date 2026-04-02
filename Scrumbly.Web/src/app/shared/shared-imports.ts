import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';

import { CardModule } from 'primeng/card';
import { ButtonModule } from 'primeng/button';
import { ToastModule } from 'primeng/toast';
import { InputTextModule } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { TabViewModule } from 'primeng/tabview';
import { TagModule } from 'primeng/tag';
import { DropdownModule } from 'primeng/dropdown';
import { ChipsModule } from 'primeng/chips';
import { DividerModule } from 'primeng/divider';

/**
 * Shared imports for standalone components.
 *
 * Keep this as small building blocks so each page can compose what it needs.
 */
export const APP_COMMON_IMPORTS = [CommonModule, RouterModule] as const;
export const APP_FORMS_IMPORTS = [FormsModule, ReactiveFormsModule] as const;
export const APP_REACTIVE_FORMS_IMPORTS = [ReactiveFormsModule] as const;

export const PRIMENG_BASE_IMPORTS = [CardModule, ButtonModule] as const;
export const PRIMENG_DATA_IMPORTS = [TableModule] as const;
export const PRIMENG_FEEDBACK_IMPORTS = [ToastModule] as const;
export const PRIMENG_INPUTS_IMPORTS = [InputTextModule] as const;
export const PRIMENG_TABS_IMPORTS = [TabViewModule] as const;
export const PRIMENG_TAGS_IMPORTS = [TagModule] as const;
export const PRIMENG_DROPDOWN_IMPORTS = [DropdownModule] as const;
export const PRIMENG_CHIPS_IMPORTS = [ChipsModule] as const;
export const PRIMENG_DIVIDER_IMPORTS = [DividerModule] as const;

// Page-level bundles (single import per component)
export const TEAM_PAGE_IMPORTS = [
  ...APP_COMMON_IMPORTS,
  ...APP_FORMS_IMPORTS,
  ...PRIMENG_BASE_IMPORTS,
  ...PRIMENG_TABS_IMPORTS,
  ...PRIMENG_FEEDBACK_IMPORTS,
  ...PRIMENG_DATA_IMPORTS,
  ...PRIMENG_TAGS_IMPORTS,
  ...PRIMENG_INPUTS_IMPORTS,
  ...PRIMENG_DROPDOWN_IMPORTS,
  ...PRIMENG_CHIPS_IMPORTS,
  ...PRIMENG_DIVIDER_IMPORTS,
] as const;

