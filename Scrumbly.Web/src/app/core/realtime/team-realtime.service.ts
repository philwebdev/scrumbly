import { Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { AuthService } from '../auth/auth.service';

export type ActiveSessionChangedDto = { storyId: string; sessionId: string | null; state: string | null };

@Injectable({ providedIn: 'root' })
export class TeamRealtimeService {
  private connection: signalR.HubConnection | null = null;
  private currentTeamId: string | null = null;
  private lastToken: string | null = null;
  private activeSessionHandler: ((payload: ActiveSessionChangedDto) => void) | null = null;

  constructor(private readonly auth: AuthService) {}

  async connect(onActiveSessionChanged: (payload: ActiveSessionChangedDto) => void) {
    const token = this.auth.accessToken() ?? null;
    if (this.connection) {
      if (this.lastToken !== token) {
        await this.disconnect();
      } else {
        // Important: even with an existing connection, update the handler so the current page receives events.
        if (this.activeSessionHandler) {
          this.connection.off('activeSessionChanged', this.activeSessionHandler);
        } else {
          // if we don't have a reference, remove all handlers for safety
          this.connection.off('activeSessionChanged');
        }
        this.activeSessionHandler = onActiveSessionChanged;
        this.connection.on('activeSessionChanged', this.activeSessionHandler);
        return;
      }
    }

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/poker', {
        accessTokenFactory: () => this.auth.accessToken() ?? '',
      })
      .withAutomaticReconnect()
      .build();

    this.activeSessionHandler = onActiveSessionChanged;
    this.connection.on('activeSessionChanged', this.activeSessionHandler);
    await this.connection.start();
    this.lastToken = token;
  }

  async joinTeam(teamId: string) {
    if (!this.connection) throw new Error('SignalR connection not started.');
    if (this.currentTeamId === teamId) return;

    if (this.currentTeamId) {
      try {
        await this.connection.invoke('LeaveTeam', this.currentTeamId);
      } catch {
        // ignore
      }
    }

    await this.connection.invoke('JoinTeam', teamId);
    this.currentTeamId = teamId;
  }

  async disconnect() {
    if (!this.connection) return;
    try {
      if (this.currentTeamId) {
        await this.connection.invoke('LeaveTeam', this.currentTeamId);
      }
    } catch {
      // ignore
    }
    await this.connection.stop();
    this.connection = null;
    this.currentTeamId = null;
    this.lastToken = null;
  }
}

