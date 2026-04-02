import { Component, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { FormBuilder, Validators } from '@angular/forms';
import { switchMap } from 'rxjs/operators';
import { MessageService } from 'primeng/api';
// Deck + Members moved to Team page
import { TeamsApi } from '../../core/api/teams.api';
import { WorkspacesApi } from '../../core/api/workspaces.api';
import { TeamDto } from '../../core/api/dto';
import { APP_IMPORTS } from '../../shared/page-imports';
import { TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-teams-page',
  standalone: true,
  imports: APP_IMPORTS,
  providers: [MessageService],
  templateUrl: './teams-page.component.html',
})
export class TeamsPageComponent {
  readonly workspaceId = signal<string>('');
  readonly teams = signal<TeamDto[]>([]);
  readonly loading = signal(false);

  createOpen = false;
  readonly canCreateTeam = signal(false);

  readonly editOpen = signal(false);
  readonly editTeamId = signal<string | null>(null);
  readonly editForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
  });

  readonly createForm = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.minLength(2)]],
  });

  // Deck + members moved to Team page

  constructor(
    private readonly route: ActivatedRoute,
    private readonly api: TeamsApi,
    private readonly workspacesApi: WorkspacesApi,
    private readonly fb: FormBuilder,
    private readonly messages: MessageService,
    private readonly translate: TranslateService,
    private readonly router: Router
  ) {
    this.route.paramMap
      .pipe(
        switchMap((p) => {
          const wid = p.get('workspaceId') ?? '';
          this.workspaceId.set(wid);
          // Determine ownership (to enable edit/create) and load teams
          this.workspacesApi.listOwned().subscribe({
            next: (owned) => this.canCreateTeam.set((owned ?? []).some((w) => w.id === wid)),
            error: () => this.canCreateTeam.set(false),
          });
          return this.api.listTeams(wid);
        })
      )
      .subscribe({
        next: (res) => {
          this.teams.set(res);
        },
        error: (e) => {
          if (e?.status === 403) {
            this.messages.add({
              severity: 'error',
              summary: this.translate.instant('common.forbidden'),
              detail: this.translate.instant('teams.forbiddenWorkspace'),
            });
            this.router.navigateByUrl('/workspaces');
            return;
          }
          this.messages.add({
            severity: 'error',
            summary: this.translate.instant('common.error'),
            detail: this.translate.instant('teams.loadFailed'),
          });
        },
      });
  }

  loadTeams() {
    const wid = this.workspaceId();
    if (!wid) return;

    this.loading.set(true);
    this.api.listTeams(wid).subscribe({
      next: (res) => {
        this.teams.set(res);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('teams.loadFailed'),
        });
      },
    });
  }

  createTeam() {
    if (this.createForm.invalid || this.loading()) return;
    const wid = this.workspaceId();
    if (!wid) return;

    this.loading.set(true);
    const { name } = this.createForm.getRawValue();
    this.api.createTeam(wid, name).subscribe({
      next: () => {
        this.createForm.reset({ name: '' });
        this.loading.set(false);
        this.createOpen = false;
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.created'),
          detail: this.translate.instant('teams.created'),
        });
        this.loadTeams();
      },
      error: () => {
        this.loading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('teams.createFailed'),
        });
      },
    });
  }

  openCreate() {
    this.createForm.reset({ name: '' });
    this.createOpen = true;
  }

  closeCreate() {
    this.createOpen = false;
  }

  openEdit(t: TeamDto) {
    this.editTeamId.set(t.id);
    this.editForm.reset({ name: t.name ?? '' });
    this.editOpen.set(true);
  }

  closeEdit() {
    this.editOpen.set(false);
    this.editTeamId.set(null);
    this.editForm.reset({ name: '' });
  }

  saveEdit() {
    const id = this.editTeamId();
    if (!id) return;
    if (this.editForm.invalid || this.loading()) return;

    this.loading.set(true);
    const { name } = this.editForm.getRawValue();
    this.api.updateTeam(id, name).subscribe({
      next: () => {
        this.loading.set(false);
        this.closeEdit();
        this.messages.add({ severity: 'success', summary: this.translate.instant('common.saved'), detail: this.translate.instant('common.saved') });
        this.loadTeams();
      },
      error: () => {
        this.loading.set(false);
        this.messages.add({ severity: 'error', summary: this.translate.instant('common.error'), detail: this.translate.instant('common.error') });
      },
    });
  }

}

