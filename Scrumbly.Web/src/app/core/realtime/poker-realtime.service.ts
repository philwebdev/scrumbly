import { Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { AuthService } from '../auth/auth.service';
import { SessionDetailsDto } from '../api/dto';

export type ParticipantsUpdatedDto = { userIds: string[] };
export type SessionFinalizedDto = { estimateValue: string };

@Injectable({ providedIn: 'root' })
export class PokerRealtimeService {
  private connection: signalR.HubConnection | null = null;
  private currentSessionId: string | null = null;
  private lastToken: string | null = null;

  constructor(private readonly auth: AuthService) {}

  async connect(handlers: {
    onSessionUpdated: (payload: SessionDetailsDto) => void;
    onParticipantsUpdated?: (payload: ParticipantsUpdatedDto) => void;
    onSessionFinalized?: (payload: SessionFinalizedDto) => void;
  }) {
    const token = this.auth.accessToken() ?? null;
    if (this.connection) {
      // if user changed, restart connection to avoid identity mixups
      if (this.lastToken !== token) {
        await this.disconnect();
      } else {
        return;
      }
    }

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/poker', {
        accessTokenFactory: () => this.auth.accessToken() ?? '',
      })
      .withAutomaticReconnect()
      .build();

    this.connection.on('sessionUpdated', (payload: SessionDetailsDto) => handlers.onSessionUpdated(payload));
    if (handlers.onParticipantsUpdated) {
      this.connection.on('participantsUpdated', (payload: ParticipantsUpdatedDto) => handlers.onParticipantsUpdated!(payload));
    }
    if (handlers.onSessionFinalized) {
      this.connection.on('sessionFinalized', (payload: SessionFinalizedDto) => handlers.onSessionFinalized!(payload));
    }

    await this.connection.start();
    this.lastToken = token;
  }

  async joinSession(sessionId: string) {
    if (!this.connection) throw new Error('SignalR connection not started.');
    if (this.currentSessionId === sessionId) return;

    if (this.currentSessionId) {
      try {
        await this.connection.invoke('LeaveSession', this.currentSessionId);
      } catch {
        // ignore
      }
    }

    await this.connection.invoke('JoinSession', sessionId);
    this.currentSessionId = sessionId;
  }

  async getParticipants(sessionId: string) {
    if (!this.connection) throw new Error('SignalR connection not started.');
    return (await this.connection.invoke('GetParticipants', sessionId)) as string[];
  }

  async disconnect() {
    if (!this.connection) return;
    try {
      if (this.currentSessionId) {
        await this.connection.invoke('LeaveSession', this.currentSessionId);
      }
    } catch {
      // ignore
    }
    await this.connection.stop();
    this.connection = null;
    this.currentSessionId = null;
    this.lastToken = null;
  }
}

