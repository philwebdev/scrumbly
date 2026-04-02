import { Component, OnDestroy, computed, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { TranslateService } from '@ngx-translate/core';
import { PokerRealtimeService } from '../../core/realtime/poker-realtime.service';
import { PokerApi } from '../../core/api/poker.api';
import { SessionDetailsDto, StoryDto } from '../../core/api/dto';
import { TeamsApi } from '../../core/api/teams.api';
import { StoriesApi } from '../../core/api/stories.api';
import { APP_IMPORTS } from '../../shared/page-imports';

@Component({
  selector: 'app-poker-session-page',
  standalone: true,
  imports: APP_IMPORTS,
  providers: [MessageService],
  templateUrl: './poker-session-page.component.html',
  styles: [
    `
      .card-btn {
        min-width: 68px;
      }
      .avatar {
        width: 36px;
        height: 36px;
        border-radius: 12px;
      }
    `,
  ],
})
export class PokerSessionPageComponent implements OnDestroy {
  readonly teamId = signal<string>('');
  readonly sessionId = signal<string>('');
  readonly workspaceId = signal<string | null>(null);

  readonly myRole = signal<string>('Developer');
  readonly isScrumMaster = computed(() => this.myRole() === 'ScrumMaster');

  readonly isFinalized = computed(() => !!this.story()?.estimateValue);
  readonly canFinalize = computed(() => this.isScrumMaster() && (this.session()?.state ?? '') === 'Closed' && !this.isFinalized());
  readonly resetDialogOpen = signal(false);
  readonly resetting = signal(false);
  readonly cancelDialogOpen = signal(false);
  readonly canceling = signal(false);

  readonly deckValues = signal<string[]>(['1', '2', '3', '5', '8', '13', '21']);
  readonly session = signal<SessionDetailsDto | null>(null);
  readonly membersById = signal<Record<string, string>>({});
  readonly story = signal<StoryDto | null>(null);
  readonly participants = signal<string[]>([]);
  readonly voteCountLabel = computed(() => {
    const count = this.session()?.votes?.length ?? 0;
    return `${count} vote${count === 1 ? '' : 's'}`;
  });

  readonly stateSeverity = computed(() => {
    const state = this.session()?.state ?? '';
    if (state === 'Open') return 'success';
    if (state === 'Revealed') return 'warning';
    if (state === 'Closed') return 'danger';
    return 'info';
  });

  readonly canVote = computed(() => (this.session()?.state ?? '') === 'Open');
  readonly canReveal = computed(() => (this.session()?.state ?? '') === 'Open');
  readonly canHide = computed(() => (this.session()?.state ?? '') === 'Revealed');
  readonly showResults = computed(() => (this.session()?.state ?? '') === 'Closed');

  readonly voteStats = computed(() => {
    const votes = this.session()?.votes ?? [];
    const revealed = (this.session()?.state ?? '') !== 'Open';

    const counts: Record<string, number> = {};
    const numeric: number[] = [];

    for (const v of votes) {
      const value = revealed ? (v.value ?? null) : null;
      if (!value) continue;
      counts[value] = (counts[value] ?? 0) + 1;
      const n = Number(value);
      if (!Number.isNaN(n) && Number.isFinite(n)) numeric.push(n);
    }

    const average = numeric.length ? numeric.reduce((a, b) => a + b, 0) / numeric.length : null;

    const deckNumeric = (this.deckValues() ?? [])
      .map((v) => ({ raw: v, n: Number(v) }))
      .filter((x) => Number.isFinite(x.n) && !Number.isNaN(x.n));

    // Winner = nearest deck value to the average (numeric decks like Fibonacci).
    // Fallback to mode for non-numeric decks (e.g. T-shirt).
    let winner: string | null = null;
    if (average !== null && deckNumeric.length) {
      let best = deckNumeric[0];
      let bestDelta = Math.abs(best.n - average);
      for (const d of deckNumeric.slice(1)) {
        const delta = Math.abs(d.n - average);
        if (delta < bestDelta) {
          best = d;
          bestDelta = delta;
        }
      }
      winner = best.raw;
    } else {
      let winnerCount = 0;
      for (const [k, c] of Object.entries(counts)) {
        if (c > winnerCount) {
          winner = k;
          winnerCount = c;
        }
      }
    }

    const distribution = Object.entries(counts)
      .map(([value, count]) => ({ value, count }))
      .sort((a, b) => b.count - a.count || a.value.localeCompare(b.value));

    return { average, winner, distribution };
  });

  readonly missingVotesCount = computed(() => {
    const part = this.participants() ?? [];
    const voted = new Set((this.session()?.votes ?? []).filter((v) => !!v.votedAt).map((v) => v.userId));
    return Math.max(0, part.filter((u) => !voted.has(u)).length);
  });

  private readonly votedUserIds = computed(() => {
    const set = new Set<string>();
    for (const v of this.session()?.votes ?? []) {
      if (v?.userId && v.votedAt) set.add(v.userId);
    }
    return set;
  });

  hasVoted(userId: string) {
    return this.votedUserIds().has(userId);
  }

  constructor(
    private readonly route: ActivatedRoute,
    private readonly router: Router,
    private readonly api: PokerApi,
    private readonly realtime: PokerRealtimeService,
    private readonly messages: MessageService,
    private readonly translate: TranslateService,
    private readonly teamsApi: TeamsApi,
    private readonly storiesApi: StoriesApi
  ) {
    const tid = this.route.snapshot.paramMap.get('teamId') ?? '';
    const sid = this.route.snapshot.paramMap.get('sessionId') ?? '';
    this.teamId.set(tid);
    this.sessionId.set(sid);
    this.workspaceId.set(this.route.snapshot.queryParamMap.get('workspaceId'));

    this.teamsApi.getMyMembership(tid).subscribe({
      next: (res) => this.myRole.set(res.role),
      error: () => this.myRole.set('Developer'),
    });

    // usernames for votes
    this.teamsApi.listMembers(tid).subscribe({
      next: (members) => {
        const map: Record<string, string> = {};
        for (const m of members ?? []) {
          map[m.userId] = m.username ?? m.userId;
        }
        this.membersById.set(map);
      },
      error: () => this.membersById.set({}),
    });

    // Initial fetch (also useful when reconnecting)
    this.api.getSession(sid).subscribe({
      next: (res) => {
        this.session.set(res);
        if (res?.deckValues?.length) this.deckValues.set(res.deckValues);
        if (res?.storyId) {
          this.storiesApi.getById(res.storyId).subscribe({
            next: (s) => this.story.set(s),
            error: () => this.story.set(null),
          });
        }
      },
      error: () =>
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.loadFailed'),
        }),
    });

    // Realtime updates
    this.realtime
      .connect({
        onSessionUpdated: (payload) => {
          if (payload?.id === this.sessionId()) {
            this.session.set(payload);
            if (payload?.deckValues?.length) this.deckValues.set(payload.deckValues);
          }
        },
        onParticipantsUpdated: (payload) => {
          const ids = payload?.userIds ?? [];
          this.participants.set(ids);
        },
        onSessionFinalized: (payload) => {
          const value = payload?.estimateValue ?? null;
          if (value) {
            const s = this.story();
            if (s) this.story.set({ ...s, estimateValue: value });
          }
          this.realtime.disconnect().catch(() => {});
        },
      })
      .then(async () => {
        await this.realtime.joinSession(this.sessionId());
        const ids = await this.realtime.getParticipants(this.sessionId());
        this.participants.set(ids ?? []);
      })
      .catch((err: any) => {
        const reason =
          err?.message ??
          err?.toString?.() ??
          null;

        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('poker.realtimeTitle'),
          detail: reason
            ? this.translate.instant('poker.realtimeFailedWithReason', { reason })
            : this.translate.instant('poker.realtimeFailed'),
        });
      });
  }

  ngOnDestroy() {
    // best-effort disconnect; the service is global, so only disconnect if it is currently connected
    this.realtime.disconnect().catch(() => {});
  }

  vote(value: string) {
    const sid = this.sessionId();
    this.api.vote(sid, value).subscribe({
      next: () =>
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('poker.votedTitle'),
          detail: this.translate.instant('poker.votedDetail', { value }),
        }),
      error: () =>
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.voteFailed'),
        }),
    });
  }

  reveal() {
    const sid = this.sessionId();
    this.api.reveal(sid).subscribe({
      next: () =>
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('poker.revealedTitle'),
          detail: this.translate.instant('poker.revealedDetail'),
        }),
      error: () =>
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.revealFailedScrumMasterOnly'),
        }),
    });
  }

  hide() {
    const sid = this.sessionId();
    this.api.hide(sid).subscribe({
      next: () =>
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('poker.hiddenTitle'),
          detail: this.translate.instant('poker.hiddenDetail'),
        }),
      error: () =>
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.hideFailedScrumMasterOnly'),
        }),
    });
  }

  close() {
    const sid = this.sessionId();
    this.api.close(sid).subscribe({
      next: () =>
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('poker.closedTitle'),
          detail: this.translate.instant('poker.closedDetail'),
        }),
      error: () =>
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.closeFailedScrumMasterOnly'),
        }),
    });
  }

  finalEstimate(value: string) {
    const sid = this.sessionId();
    this.api.finalEstimate(sid, value).subscribe({
      next: () => {
        const s = this.story();
        if (s) this.story.set({ ...s, estimateValue: value });
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('common.saved'),
          detail: this.translate.instant('poker.finalEstimateSaved', { value }),
        });
      },
      error: () =>
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.finalEstimateFailedScrumMasterOnly'),
        }),
    });
  }

  backToStories() {
    const tid = this.teamId();
    const wid = this.workspaceId();
    return this.router.navigate(['/teams', tid, 'stories'], { queryParams: wid ? { workspaceId: wid } : undefined });
  }

  openCancelDialog() {
    if (this.isFinalized()) return;
    if ((this.session()?.state ?? '') === 'Closed') return;
    this.cancelDialogOpen.set(true);
  }

  cancelCancelDialog() {
    this.cancelDialogOpen.set(false);
  }

  async confirmCancelVoting() {
    if (this.isFinalized()) return;
    if ((this.session()?.state ?? '') === 'Closed') return;

    // Developer can't close sessions: we just warn and navigate away.
    if (!this.isScrumMaster()) {
      this.cancelDialogOpen.set(false);
      this.messages.add({
        severity: 'warn',
        summary: this.translate.instant('poker.cancelVotingTitle'),
        detail: this.translate.instant('poker.cancelVotingDeveloperWarning'),
      });
      await this.backToStories();
      return;
    }

    const sid = this.sessionId();
    this.canceling.set(true);
    this.api.close(sid).subscribe({
      next: async () => {
        this.canceling.set(false);
        this.cancelDialogOpen.set(false);
        this.messages.add({
          severity: 'success',
          summary: this.translate.instant('poker.cancelVotingTitle'),
          detail: this.translate.instant('poker.cancelVotingClosed'),
        });
        await this.backToStories();
      },
      error: () => {
        this.canceling.set(false);
        this.messages.add({
          severity: 'error',
          summary: this.translate.instant('common.error'),
          detail: this.translate.instant('poker.cancelVotingFailed'),
        });
      },
    });
  }

  openResetDialog() {
    if (!this.isScrumMaster() || !this.isFinalized()) return;
    this.resetDialogOpen.set(true);
  }

  cancelResetDialog() {
    this.resetDialogOpen.set(false);
  }

  confirmResetAndRestart() {
    if (!this.isScrumMaster() || !this.isFinalized()) return;
    const storyId = this.story()?.id ?? null;
    if (!storyId) return;

    this.resetting.set(true);
    this.api.resetEstimateAndRestart(storyId).subscribe({
      next: async (res) => {
        const id = (res as any)?.id ?? null;
        this.resetting.set(false);
        this.resetDialogOpen.set(false);
        if (!id) return;
        const tid = this.teamId();
        const wid = this.workspaceId();
        await this.router.navigate(['/teams', tid, 'poker-sessions', id], { queryParams: wid ? { workspaceId: wid } : undefined });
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
}

