import { Component, OnDestroy, computed, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { FormBuilder, Validators } from '@angular/forms';
import { switchMap } from 'rxjs/operators';

import { MessageService } from 'primeng/api';
import { TeamDto, TeamSettingsDto, TeamMemberDto, MyTeamMembershipDto, ActiveSessionDto, StoryDto, StoryTaskDto } from '../../core/api/dto';
import { TeamsApi } from '../../core/api/teams.api';
import { AuthService } from '../../core/auth/auth.service';
import { StoriesApi } from '../../core/api/stories.api';
import { PokerApi } from '../../core/api/poker.api';
import { TeamRealtimeService } from '../../core/realtime/team-realtime.service';
import { APP_IMPORTS } from '../../shared/page-imports';
import { TranslateService } from '@ngx-translate/core';

@Component({
  selector: 'app-team-page',
  standalone: true,
  imports: APP_IMPORTS,
  providers: [MessageService],
  templateUrl: './team-page.component.html',
})
export class TeamPageComponent implements OnDestroy {
  readonly workspaceId = signal<string>('');
  readonly teamId = signal<string>('');
  readonly teamName = signal<string>('');

  // stories
  readonly stories = signal<StoryDto[]>([]);
  readonly storiesLoading = signal(false);
  readonly startingStoryId = signal<string | null>(null);
  readonly storyActiveSessionId = signal<Record<string, string | null>>({});
  readonly pokerStateByStoryId = signal<Record<string, string | null>>({});
  readonly deckNumericValues = signal<number[]>([]);

  readonly filterStatus = signal<string[]>([]);
  readonly filterAssignee = signal<string[]>([]); // includes '' for unassigned
  readonly filterPokerState = signal<string[]>([]); // includes 'None'
  readonly filterEstimateMin = signal<number | null>(null);
  readonly filterEstimateMax = signal<number | null>(null);

  readonly pokerStateOptions = computed(() => [
    { label: 'Open', value: 'Open' },
    { label: 'Revealed', value: 'Revealed' },
    { label: 'Closed', value: 'Closed' },
    { label: 'None', value: 'None' },
  ]);

  readonly estimateRangeOptions = computed(() => {
    const vals = this.deckNumericValues();
    return (vals ?? []).map((n) => ({ label: String(n), value: n }));
  });

  readonly filteredStories = computed(() => {
    const items = this.stories() ?? [];
    const statuses = this.filterStatus();
    const assignees = this.filterAssignee();
    const pokers = this.filterPokerState();
    const min = this.filterEstimateMin();
    const max = this.filterEstimateMax();
    const pokerStates = this.pokerStateByStoryId() ?? {};
    const activeIds = this.storyActiveSessionId() ?? {};

    return items.filter((s) => {
      if (statuses?.length && !statuses.includes(s.status)) return false;

      if (assignees?.length) {
        const a = (s.assigneeUserId ?? null) as string | null;
        const normalized = a ?? '';
        if (!assignees.includes(normalized)) return false;
      }

      if (pokers?.length) {
        const sid = activeIds[s.id] ?? null;
        const st = (pokerStates[s.id] ?? null) as string | null;
        const matchNone = pokers.includes('None');
        const matchStates = pokers.filter((x) => x !== 'None');
        const hasSession = !!sid;
        if (!hasSession) return matchNone;
        if (!matchStates.length) return true;
        if (!st) return false;
        if (!matchStates.includes(st)) return false;
      }

      if (min !== null || max !== null) {
        const n = s.estimateValue !== null ? Number(s.estimateValue) : NaN;
        if (!Number.isFinite(n)) return false;
        if (min !== null && n < min) return false;
        if (max !== null && n > max) return false;
      }

      return true;
    });
  });
  readonly statusOptions = [
    'Backlog',
    'Ready',
    'InProgress',
    'InReview',
    'Blocked',
    'Done',
    'Canceled',
    'Archived',
  ].map((s) => ({ label: s, value: s }));

  readonly memberOptions = computed(() => (this.members() ?? []).map((m) => ({ label: m.username ?? m.userId, value: m.userId })));
  readonly memberNameById = computed(() => {
    const map: Record<string, string> = {};
    for (const m of this.members() ?? []) map[m.userId] = m.username ?? m.userId;
    return map;
  });

  assigneeLabel(userId: string | null | undefined) {
    const id = userId ?? null;
    if (!id) return this.translate.instant('common.unassigned');
    return this.memberNameById()[id] ?? id;
  }

  assigneeLockedForDeveloper(story: StoryDto | null): boolean {
    if (!story || this.isScrumMaster()) return false;
    if (!this.teamSettings()?.selfAssignStories) return true;
    const uid = this.auth.userId();
    if (!uid) return true;
    const a = story.assigneeUserId ?? null;
    if (!a) return false;
    return a !== uid;
  }

  storySaveDisabled(): boolean {
    if (this.savingStory()) return true;
    if (this.isScrumMaster()) return !this.editTitle().trim();
    const s = this.teamSettings();
    if (!s) return true;
    if (s.devCanEditTitle && !this.editTitle().trim()) return true;
    if (!s.devCanEditTitle && !s.devCanEditDescription) return true;
    return false;
  }

  readonly statusFilterOptions = computed(() => [{ label: 'All statuses', value: null as any }, ...this.statusOptions]);

  readonly assigneeFilterOptions = computed(() => [
    { label: 'All assignees', value: null as any },
    { label: this.translate.instant('common.unassigned'), value: '' as any },
    ...this.memberOptions().map((x) => ({ label: x.label, value: x.value })),
  ]);

  readonly pokerFilterOptions = computed(() => [{ label: 'All voting states', value: null as any }, ...this.pokerStateOptions()]);

  readonly estimateMinOptions = computed(() => [{ label: 'Min', value: null as any }, ...this.estimateRangeOptions()]);
  readonly estimateMaxOptions = computed(() => [{ label: 'Max', value: null as any }, ...this.estimateRangeOptions()]);

  readonly assigneeMultiOptions = computed(() => [{ label: this.translate.instant('common.unassigned'), value: '' as any }, ...this.memberOptions()]);
  readonly pokerMultiOptions = computed(() => [{ label: 'None', value: 'None' as any }, ...this.pokerStateOptions()]);

  readonly filtersDialogOpen = signal(false);
  openFilters() {
    this.filtersDialogOpen.set(true);
  }
  closeFilters() {
    this.filtersDialogOpen.set(false);
  }

  clearFilters() {
    this.filterStatus.set([]);
    this.filterAssignee.set([]);
    this.filterPokerState.set([]);
    this.filterEstimateMin.set(null);
    this.filterEstimateMax.set(null);
  }

  private summarize(values: string[], resolveLabel: (v: string) => string, max = 2) {
    const labels = (values ?? []).map(resolveLabel).filter((x) => !!x);
    if (!labels.length) return null;
    const head = labels.slice(0, max).join(', ');
    const rest = labels.length - max;
    return rest > 0 ? `${head} +${rest}` : head;
  }

  readonly statusSummary = computed(() => this.summarize(this.filterStatus(), (v) => v));
  readonly assigneeSummary = computed(() =>
    this.summarize(this.filterAssignee(), (v) => {
      if (v === '') return this.translate.instant('common.unassigned');
      return this.members().find((m) => m.userId === v)?.username ?? v;
    })
  );
  readonly pokerSummary = computed(() => this.summarize(this.filterPokerState(), (v) => v));

  readonly activeFilterChips = computed(() => {
    const chips: { kind: 'status' | 'assignee' | 'poker' | 'min' | 'max'; label: string }[] = [];
    if (this.statusSummary()) chips.push({ kind: 'status', label: `Status: ${this.statusSummary()}` });
    if (this.assigneeSummary()) chips.push({ kind: 'assignee', label: `${this.translate.instant('common.assignee')}: ${this.assigneeSummary()}` });
    if (this.pokerSummary()) chips.push({ kind: 'poker', label: `Voting: ${this.pokerSummary()}` });
    if (this.filterEstimateMin() !== null) chips.push({ kind: 'min', label: `${this.translate.instant('common.estimate')} min: ${this.filterEstimateMin()}` });
    if (this.filterEstimateMax() !== null) chips.push({ kind: 'max', label: `${this.translate.instant('common.estimate')} max: ${this.filterEstimateMax()}` });
    return chips;
  });

  removeFilterChip(chip: { kind: 'status' | 'assignee' | 'poker' | 'min' | 'max' }) {
    if (chip.kind === 'status') this.filterStatus.set([]);
    if (chip.kind === 'assignee') this.filterAssignee.set([]);
    if (chip.kind === 'poker') this.filterPokerState.set([]);
    if (chip.kind === 'min') this.filterEstimateMin.set(null);
    if (chip.kind === 'max') this.filterEstimateMax.set(null);
  }

  readonly taskDialogOpen = signal(false);
  readonly taskDialogStory = signal<StoryDto | null>(null);
  readonly tasksLoading = signal(false);
  readonly tasks = signal<StoryTaskDto[]>([]);
  newTaskTitle = '';
  readonly editStoryDialogOpen = signal(false);
  readonly editStory = signal<StoryDto | null>(null);
  readonly editTitle = signal<string>('');
  readonly editDescription = signal<string>('');
  readonly savingStory = signal(false);

  readonly storyForm = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.minLength(2)]],
    description: [''],
  });

  // members
  readonly members = signal<TeamMemberDto[]>([]);
  readonly membersLoading = signal(false);
  readonly myRole = signal<string>('Developer');
  readonly isScrumMaster = computed(() => this.myRole() === 'ScrumMaster');

  readonly teamSettings = signal<TeamSettingsDto | null>(null);
  teamConfigDraft = {
    selfAssignStories: true,
    devCanEditTitle: false,
    devCanEditDescription: false,
    devCanEditStatus: false,
  };
  readonly savingTeamConfig = signal(false);

  readonly canDeveloperEditStory = computed(() => {
    if (this.isScrumMaster()) return false;
    const s = this.teamSettings();
    if (!s) return false;
    return s.selfAssignStories || s.devCanEditTitle || s.devCanEditDescription || s.devCanEditStatus;
  });

  readonly assigneeEditOptions = computed(() => {
    const unassigned = { label: this.translate.instant('common.unassigned'), value: null as string | null };
    if (this.isScrumMaster()) return [unassigned, ...this.memberOptions()];
    const uid = this.auth.userId();
    const s = this.teamSettings();
    if (!s?.selfAssignStories || !uid) return [unassigned];
    const self = this.members().find((m) => m.userId === uid);
    return [unassigned, { label: self?.username ?? uid, value: uid }];
  });

  readonly resetDialogOpen = signal(false);
  readonly resetting = signal(false);
  readonly resetStoryId = signal<string | null>(null);
  newMemberUsername = '';
  newMemberRole: string = 'Developer';
  readonly teamRoles = [
    { label: 'ScrumMaster', value: 'ScrumMaster' },
    { label: 'Developer', value: 'Developer' },
  ];

  // deck
  readonly selectedDeckType = signal<string>('Fibonacci');
  readonly deckValuesJson = signal<string>('["1","2","3","5","8","13","21"]');
  readonly deckValues = signal<string[]>(['1', '2', '3', '5', '8', '13', '21']);
  readonly deckValuesError = signal<string | null>(null);
  readonly savingDeck = signal(false);
  readonly deckTypes = [
    { label: 'Fibonacci', value: 'Fibonacci' },
    { label: 'PowersOfTwo', value: 'PowersOfTwo' },
    { label: 'Tshirt', value: 'Tshirt' },
    { label: 'Custom', value: 'Custom' },
  ];

  private joinedRealtime = false;

  readonly createStoryDialogOpen = signal(false);
  openCreateStory() {
    this.createStoryDialogOpen.set(true);
  }
  closeCreateStory() {
    this.createStoryDialogOpen.set(false);
    this.storyForm.reset({ title: '', description: '' });
  }

  constructor(
    private readonly route: ActivatedRoute,
    private readonly teamsApi: TeamsApi,
    private readonly storiesApi: StoriesApi,
    private readonly pokerApi: PokerApi,
    private readonly fb: FormBuilder,
    private readonly router: Router,
    private readonly teamRealtime: TeamRealtimeService,
    private readonly messages: MessageService,
    private readonly translate: TranslateService,
    private readonly auth: AuthService
  ) {
    this.route.paramMap
      .pipe(
        switchMap((p) => {
          const wid = p.get('workspaceId') ?? '';
          const tid = p.get('teamId') ?? '';
          this.workspaceId.set(wid);
          this.teamId.set(tid);
          return this.teamsApi.listTeams(wid);
        })
      )
      .subscribe({
        next: (teams) => {
          const t = teams.find((x) => x.id === this.teamId()) ?? null;
          this.teamName.set(t?.name ?? 'Team');
          this.refreshAll();
          this.ensureRealtimeJoined();
        },
        error: () =>
          this.messages.add({
            severity: 'error',
            summary: this.translate.instant('common.error'),
            detail: this.translate.instant('team.loadFailed'),
          }),
      });
  }

  refreshAll() {
    this.loadMyRole();
    this.loadStories();
    this.loadMembers();
    this.loadTeamSettings();
  }

  private ensureRealtimeJoined() {
    if (this.joinedRealtime) return;
    const teamId = this.teamId();
    if (!teamId) return;

    this.joinedRealtime = true;
    this.teamRealtime
      .connect((payload) => {
        if (!payload?.storyId) return;
        const current = { ...(this.storyActiveSessionId() ?? {}) };
        const st = { ...(this.pokerStateByStoryId() ?? {}) };
        const state = (payload.state ?? '').toString();
        current[payload.storyId] = payload.sessionId && state !== 'Closed' ? payload.sessionId : null;
        st[payload.storyId] = payload.sessionId ? state : null;
        this.storyActiveSessionId.set(current);
        this.pokerStateByStoryId.set(st);
      })
      .then(() => this.teamRealtime.joinTeam(teamId))
      .catch(() => {
        // Keep UI working even if realtime fails; "Participate" might require manual refresh.
      });
  }

  loadMyRole() {
    const tid = this.teamId();
    if (!tid) return;
    this.teamsApi.getMyMembership(tid).subscribe({
      next: (res) => {
        this.myRole.set(res.role);
        this.loadTeamSettings();
      },
      error: () => this.myRole.set('Developer'),
    });
  }

  // stories
  loadStories() {
    const tid = this.teamId();
    if (!tid) return;
    this.storiesLoading.set(true);
    this.storiesApi.list(tid).subscribe({
      next: (res) => {
        this.stories.set(res);
        this.loadActiveSessions(res);
        this.storiesLoading.set(false);
      },
      error: () => {
        this.storiesLoading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('stories.loadFailed'),
        });
      },
    });
  }

  private loadActiveSessions(stories: StoryDto[]) {
    // Developer needs "Participate" only when a session exists.
    if (!stories?.length) {
      this.storyActiveSessionId.set({});
      return;
    }

    // Update incrementally: even if one request hangs/fails, others can still enable "Participate".
    const map: Record<string, string | null> = { ...(this.storyActiveSessionId() ?? {}) };
    const stMap: Record<string, string | null> = { ...(this.pokerStateByStoryId() ?? {}) };

    // ensure keys exist so template can react ASAP
    for (const s of stories) {
      // always reset to avoid stale "Participate" when returning to the page
      map[s.id] = null;
      stMap[s.id] = null;
    }
    this.storyActiveSessionId.set({ ...map });
    this.pokerStateByStoryId.set({ ...stMap });

    for (const s of stories) {
      this.storiesApi.getActivePokerSession(s.id).subscribe({
        next: (r) => {
          const state = (r?.state ?? '').toString();
          map[s.id] = r?.sessionId && state !== 'Closed' ? r.sessionId : null;
          stMap[s.id] = r?.sessionId ? state : null;
          this.storyActiveSessionId.set({ ...map });
          this.pokerStateByStoryId.set({ ...stMap });
        },
        error: () => {
          map[s.id] = null;
          stMap[s.id] = null;
          this.storyActiveSessionId.set({ ...map });
          this.pokerStateByStoryId.set({ ...stMap });
        },
      });
    }
  }

  loadTeamSettings() {
    const tid = this.teamId();
    if (!tid) return;
    this.teamsApi.getSettings(tid).subscribe({
      next: (s) => {
        this.teamSettings.set(s);
        this.teamConfigDraft.selfAssignStories = s.selfAssignStories;
        this.teamConfigDraft.devCanEditTitle = s.devCanEditTitle;
        this.teamConfigDraft.devCanEditDescription = s.devCanEditDescription;
        this.teamConfigDraft.devCanEditStatus = s.devCanEditStatus;
        try {
          const raw = JSON.parse(s.deckValuesJson ?? '[]') as string[];
          const nums = (raw ?? [])
            .map((v) => Number(v))
            .filter((n) => Number.isFinite(n))
            .sort((a, b) => a - b);
          this.deckNumericValues.set(nums);
        } catch {
          this.deckNumericValues.set([]);
        }
        if (this.isScrumMaster()) {
          this.selectedDeckType.set(s.deckType);
          this.deckValuesJson.set(s.deckValuesJson);
          this.syncDeckValuesFromJson(s.deckValuesJson);
        }
      },
      error: () => {
        this.deckNumericValues.set([]);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('team.settingsLoadFailed'),
        });
      },
    });
  }

  ngOnDestroy() {
    this.teamRealtime.disconnect().catch(() => {});
  }

  createStory() {
    if (!this.isScrumMaster()) return;
    if (this.storyForm.invalid || this.storiesLoading()) return;
    const tid = this.teamId();
    if (!tid) return;
    this.storiesLoading.set(true);
    const { title, description } = this.storyForm.getRawValue();
    this.storiesApi.create(tid, title, description || null).subscribe({
      next: () => {
        this.storyForm.reset({ title: '', description: '' });
        this.storiesLoading.set(false);
        this.createStoryDialogOpen.set(false);
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.created'),
          detail: this.translate.instant('stories.created'),
        });
        this.loadStories();
      },
      error: () => {
        this.storiesLoading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('stories.createFailed'),
        });
      },
    });
  }

  startPoker(storyId: string) {
    if (!this.isScrumMaster()) return;
    const tid = this.teamId();
    if (!tid) return;
    this.startingStoryId.set(storyId);
    this.pokerApi.createSession(storyId).subscribe({
      next: async (res: any) => {
        const sessionId = res?.id;
        this.startingStoryId.set(null);
        if (!sessionId) {
          this.messages.add({
            severity: 'error',
            summary: this.translate.instant('common.error'),
            detail: this.translate.instant('poker.noSessionId'),
          });
          return;
        }
        await this.router.navigate(['/teams', tid, 'poker-sessions', sessionId], {
          queryParams: { workspaceId: this.workspaceId() },
        });
      },
      error: () => {
        this.startingStoryId.set(null);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.startFailedScrumMasterOnly'),
        });
      },
    });
  }

  participate(storyId: string) {
    const tid = this.teamId();
    if (!tid) return;
    const sessionId = this.storyActiveSessionId()[storyId] ?? null;
    if (!sessionId) {
      this.messages.add({
        severity: 'info',
        summary: this.translate.instant('poker.notStartedTitle'),
        detail: this.translate.instant('poker.noActiveSession'),
      });
      return;
    }
    this.router.navigate(['/teams', tid, 'poker-sessions', sessionId], { queryParams: { workspaceId: this.workspaceId() } });
  }

  openResetDialog(storyId: string) {
    if (!this.isScrumMaster()) return;
    this.resetStoryId.set(storyId);
    this.resetDialogOpen.set(true);
  }

  cancelResetDialog() {
    this.resetDialogOpen.set(false);
    this.resetStoryId.set(null);
  }

  confirmResetAndRestart() {
    if (!this.isScrumMaster()) return;
    const storyId = this.resetStoryId();
    if (!storyId) return;

    this.resetting.set(true);
    this.pokerApi.resetEstimateAndRestart(storyId).subscribe({
      next: async (res: any) => {
        const sessionId = res?.id ?? null;
        this.resetting.set(false);
        this.resetDialogOpen.set(false);
        this.resetStoryId.set(null);
        if (!sessionId) return;
        const tid = this.teamId();
        await this.router.navigate(['/teams', tid, 'poker-sessions', sessionId], { queryParams: { workspaceId: this.workspaceId() } });
      },
      error: () => {
        this.resetting.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.resetEstimateFailed'),
        });
      },
    });
  }

  // members
  loadMembers() {
    const tid = this.teamId();
    if (!tid) return;
    this.membersLoading.set(true);
    this.teamsApi.listMembers(tid).subscribe({
      next: (res) => {
        this.members.set(res);
        this.membersLoading.set(false);
      },
      error: () => {
        this.membersLoading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('team.membersLoadFailed'),
        });
      },
    });
  }

  openEditStory(story: StoryDto) {
    this.editStory.set(story);
    this.editTitle.set(story.title ?? '');
    this.editDescription.set(story.description ?? '');
    this.editStoryDialogOpen.set(true);
    if (this.isScrumMaster()) {
      this.taskDialogStory.set(story);
      this.loadTasks();
    } else {
      this.taskDialogStory.set(null);
      this.tasks.set([]);
    }
  }

  closeEditStory() {
    this.editStoryDialogOpen.set(false);
    this.editStory.set(null);
    this.editTitle.set('');
    this.editDescription.set('');
    this.taskDialogStory.set(null);
    this.tasks.set([]);
    this.newTaskTitle = '';
  }

  saveStory(
    patch: { title?: string; status?: string; description?: string | null; assigneeUserId?: string | null },
    opts?: { closeModal?: boolean }
  ) {
    const story = this.editStory();
    if (!story) return;
    const tid = this.teamId();
    if (!tid) return;

    let body: Record<string, string | null | undefined> = { ...patch };
    if (!this.isScrumMaster()) {
      const s = this.teamSettings();
      if (!s || !this.canDeveloperEditStory()) return;
      body = {};
      if (patch.title !== undefined && s.devCanEditTitle) body['title'] = patch.title;
      if (patch.description !== undefined && s.devCanEditDescription) body['description'] = patch.description;
      if (patch.status !== undefined && s.devCanEditStatus) body['status'] = patch.status;
      if (patch.assigneeUserId !== undefined && s.selfAssignStories) body['assigneeUserId'] = patch.assigneeUserId;
      if (Object.keys(body).length === 0) return;
    }

    this.savingStory.set(true);
    this.storiesApi.update(tid, story.id, body as any).subscribe({
      next: () => {
        this.savingStory.set(false);
        this.loadStories();
        if (opts?.closeModal) {
          this.messages.add({
            severity: 'success',
            summary: this.translate.instant('common.saved'),
            detail: this.translate.instant('stories.storySaved'),
          });
          this.closeEditStory();
        }
      },
      error: () => {
        this.savingStory.set(false);
        this.messages.add({ severity: 'error', summary: this.translate.instant('common.error'), detail: this.translate.instant('common.error') });
      },
    });
  }

  openTasks(story: StoryDto) {
    this.taskDialogStory.set(story);
    this.taskDialogOpen.set(true);
    this.loadTasks();
  }

  closeTasks() {
    this.taskDialogOpen.set(false);
    this.taskDialogStory.set(null);
    this.tasks.set([]);
    this.newTaskTitle = '';
  }

  loadTasks() {
    const storyId = this.taskDialogStory()?.id ?? null;
    if (!storyId) return;
    this.tasksLoading.set(true);
    this.storiesApi.listTasks(storyId).subscribe({
      next: (res) => {
        this.tasks.set(res ?? []);
        this.tasksLoading.set(false);
      },
      error: () => this.tasksLoading.set(false),
    });
  }

  addTask() {
    if (!this.isScrumMaster()) return;
    const storyId = this.taskDialogStory()?.id ?? null;
    const title = (this.newTaskTitle ?? '').trim();
    if (!storyId || !title) return;
    this.tasksLoading.set(true);
    this.storiesApi.createTask(storyId, title).subscribe({
      next: () => {
        this.newTaskTitle = '';
        this.loadTasks();
      },
      error: () => this.tasksLoading.set(false),
    });
  }

  toggleTaskDone(t: StoryTaskDto, done: boolean) {
    if (!this.isScrumMaster()) return;
    this.storiesApi.updateTask(t.storyId, t.id, { isDone: done }).subscribe({ next: () => this.loadTasks() });
  }

  assignTask(t: StoryTaskDto, userId: string | null) {
    if (!this.isScrumMaster()) return;
    this.storiesApi.updateTask(t.storyId, t.id, { assigneeUserId: userId ?? '' }).subscribe({ next: () => this.loadTasks() });
  }

  deleteTask(t: StoryTaskDto) {
    if (!this.isScrumMaster()) return;
    this.storiesApi.deleteTask(t.storyId, t.id).subscribe({ next: () => this.loadTasks() });
  }

  addMember() {
    const tid = this.teamId();
    if (!tid) return;
    const username = (this.newMemberUsername ?? '').trim();
    if (!username) return;
    this.membersLoading.set(true);
    this.teamsApi.inviteMember(tid, username, this.newMemberRole).subscribe({
      next: (res: any) => {
        this.newMemberUsername = '';
        this.membersLoading.set(false);
        const temp = res?.temporaryPassword;
        const detail = temp
          ? this.translate.instant('team.temporaryPassword', { value: temp })
          : this.translate.instant('team.memberInvited');
        this.messages.add({ severity: 'success', summary: this.translate.instant('team.invitedTitle'), detail });
        this.loadMembers();
      },
      error: (e) => {
        this.membersLoading.set(false);
        const msg =
          e?.status === 409
            ? this.translate.instant('team.alreadyMember')
            : this.translate.instant('team.inviteFailedScrumMasterOnly');
        this.messages.add({ severity: 'error', summary: this.translate.instant('common.error'), detail: msg });
      },
    });
  }

  updateMemberRole(userId: string, role: string) {
    const tid = this.teamId();
    if (!tid) return;
    this.membersLoading.set(true);
    this.teamsApi.updateMemberRole(tid, userId, role).subscribe({
      next: () => {
        this.membersLoading.set(false);
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.saved'),
          detail: this.translate.instant('team.roleUpdated'),
        });
        this.loadMembers();
      },
      error: () => {
        this.membersLoading.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('team.updateRoleFailedScrumMasterOnly'),
        });
      },
    });
  }

  removeMember(userId: string) {
    const tid = this.teamId();
    if (!tid) return;
    this.membersLoading.set(true);
    this.teamsApi.removeMember(tid, userId).subscribe({
      next: () => {
        this.membersLoading.set(false);
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.removed'),
          detail: this.translate.instant('team.memberRemoved'),
        });
        this.loadMembers();
      },
      error: (e) => {
        this.membersLoading.set(false);
        const msg =
          e?.status === 400
            ? this.translate.instant('team.mustHaveScrumMaster')
            : this.translate.instant('team.removeMemberFailedScrumMasterOnly');
        this.messages.add({ severity: 'error', summary: this.translate.instant('common.error'), detail: msg });
      },
    });
  }

  // deck
  onDeckTypeChange(deckType: string) {
    this.selectedDeckType.set(deckType);
    if (deckType === 'Fibonacci') this.setDeckPreset(['1', '2', '3', '5', '8', '13', '21']);
    if (deckType === 'PowersOfTwo') this.setDeckPreset(['1', '2', '4', '8', '16', '32']);
    if (deckType === 'Tshirt') this.setDeckPreset(['XS', 'S', 'M', 'L', 'XL']);
    if (deckType === 'Custom') this.deckValuesError.set(null);
  }

  onDeckValuesChange(values: string[]) {
    const cleaned = (values ?? []).map((v) => (v ?? '').toString().trim()).filter((v) => !!v);
    this.deckValues.set(cleaned);
    this.deckValuesJson.set(JSON.stringify(cleaned));

    if (this.selectedDeckType() === 'Custom' && cleaned.length === 0) {
      this.deckValuesError.set(this.translate.instant('team.deckMustHaveValue'));
      return;
    }
    this.deckValuesError.set(null);
  }

  saveDeck() {
    const tid = this.teamId();
    if (!tid) return;
    this.savingDeck.set(true);
    this.teamsApi.updateDeck(tid, this.selectedDeckType(), this.deckValuesJson()).subscribe({
      next: () => {
        this.savingDeck.set(false);
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.saved'),
          detail: this.translate.instant('team.deckSaved'),
        });
      },
      error: () => {
        this.savingDeck.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('team.deckSaveFailedScrumMasterOnly'),
        });
      },
    });
  }

  saveTeamConfiguration() {
    const tid = this.teamId();
    if (!tid) return;
    this.savingTeamConfig.set(true);
    this.teamsApi
      .updateTeamConfiguration(tid, {
        selfAssignStories: this.teamConfigDraft.selfAssignStories,
        devCanEditTitle: this.teamConfigDraft.devCanEditTitle,
        devCanEditDescription: this.teamConfigDraft.devCanEditDescription,
        devCanEditStatus: this.teamConfigDraft.devCanEditStatus,
      })
      .subscribe({
        next: () => {
          this.savingTeamConfig.set(false);
          this.loadTeamSettings();
          this.messages.add({
            severity: 'success',
            summary: this.translate.instant('common.saved'),
            detail: this.translate.instant('team.teamConfigSaved'),
          });
        },
        error: () => {
          this.savingTeamConfig.set(false);
          this.messages.add({
            severity: 'error',
            summary: this.translate.instant('common.error'),
            detail: this.translate.instant('team.teamConfigSaveFailed'),
          });
        },
      });
  }

  private setDeckPreset(values: string[]) {
    this.deckValuesError.set(null);
    this.deckValues.set(values);
    this.deckValuesJson.set(JSON.stringify(values));
  }

  private syncDeckValuesFromJson(json: string) {
    try {
      const parsed = JSON.parse(json) as string[];
      if (Array.isArray(parsed)) {
        const cleaned = parsed.map((v) => (v ?? '').toString().trim()).filter((v) => !!v);
        this.deckValues.set(cleaned);
        this.deckValuesError.set(null);
        return;
      }
    } catch {
      // ignore
    }
    this.deckValues.set([]);
    this.deckValuesError.set(this.translate.instant('team.deckValuesInvalid'));
  }
}

