import { Component, signal } from '@angular/core';
import { FormBuilder, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth/auth.service';
import { MessageService } from 'primeng/api';
import { WorkspacesApi } from '../../core/api/workspaces.api';
import { WorkspaceDto } from '../../core/api/dto';
import { APP_IMPORTS } from '../../shared/page-imports';
import { TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-workspaces-page',
  standalone: true,
  imports: APP_IMPORTS,
  providers: [MessageService],
  templateUrl: './workspaces-page.component.html',
  styles: [],
})
export class WorkspacesPageComponent {
  readonly items = signal<WorkspaceDto[]>([]);
  readonly canCreateWorkspace = signal(false);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly ownedWorkspaceIds = signal<Set<string>>(new Set());

  readonly editOpen = signal(false);
  readonly editWorkspaceId = signal<string | null>(null);
  readonly editForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
  });

  readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
  });

  constructor(
    private readonly api: WorkspacesApi,
    private readonly fb: FormBuilder,
    private readonly auth: AuthService,
    private readonly messages: MessageService,
    private readonly translate: TranslateService
  ) {
    this.load();
  }

  load() {
    this.error.set(null);
    this.loading.set(true);

    this.api.listMine().subscribe({
      next: (res) => {
        this.items.set(res);
        // If you have at least one owned workspace, allow creating new ones.
        this.api.listOwned().subscribe({
          next: (owned) => {
            const ids = new Set((owned ?? []).map((x) => x.id));
            this.ownedWorkspaceIds.set(ids);
            this.canCreateWorkspace.set(ids.size > 0);
          },
          error: () => {
            this.ownedWorkspaceIds.set(new Set());
            this.canCreateWorkspace.set(false);
          },
        });
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('workspaces.loadFailed'));
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('workspaces.loadFailed'),
        });
      },
    });
  }

  create() {
    if (this.form.invalid || this.loading()) return;

    this.error.set(null);
    this.loading.set(true);

    const { name } = this.form.getRawValue();
    this.api.create(name).subscribe({
      next: () => {
        this.form.reset({ name: '' });
        this.load();
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.created'),
          detail: this.translate.instant('workspaces.created'),
        });
      },
      error: () => {
        this.loading.set(false);
        this.error.set(this.translate.instant('workspaces.createFailed'));
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('workspaces.createFailed'),
        });
      },
    });
  }

  canEditWorkspace(workspaceId: string) {
    return this.ownedWorkspaceIds().has(workspaceId);
  }

  openEdit(w: WorkspaceDto) {
    this.editWorkspaceId.set(w.id);
    this.editForm.reset({ name: w.name ?? '' });
    this.editOpen.set(true);
  }

  closeEdit() {
    this.editOpen.set(false);
    this.editWorkspaceId.set(null);
    this.editForm.reset({ name: '' });
  }

  saveEdit() {
    const id = this.editWorkspaceId();
    if (!id) return;
    if (this.editForm.invalid || this.loading()) return;

    this.loading.set(true);
    const { name } = this.editForm.getRawValue();
    this.api.update(id, name).subscribe({
      next: () => {
        this.loading.set(false);
        this.closeEdit();
        this.load();
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.saved'),
          detail: this.translate.instant('common.saved'),
        });
      },
      error: () => {
        this.loading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('common.error'),
        });
      },
    });
  }

  logout() {
    this.auth.logout();
    location.assign('/login');
  }
}

