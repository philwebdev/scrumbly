import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { SessionDetailsDto } from './dto';

@Injectable({ providedIn: 'root' })
export class PokerApi {
  constructor(private readonly http: HttpClient) {}

  createSession(storyId: string) {
    return this.http.post<{ id: string }>(`/api/stories/${storyId}/poker-sessions`, {});
  }

  getSession(sessionId: string) {
    return this.http.get<SessionDetailsDto>(`/api/poker-sessions/${sessionId}`);
  }

  vote(sessionId: string, value: string) {
    return this.http.post(`/api/poker-sessions/${sessionId}/vote`, { value });
  }

  reveal(sessionId: string) {
    return this.http.post(`/api/poker-sessions/${sessionId}/reveal`, {});
  }

  hide(sessionId: string) {
    return this.http.post(`/api/poker-sessions/${sessionId}/hide`, {});
  }

  close(sessionId: string) {
    return this.http.post(`/api/poker-sessions/${sessionId}/close`, {});
  }

  finalEstimate(sessionId: string, value: string) {
    return this.http.post(`/api/poker-sessions/${sessionId}/final-estimate`, { value });
  }

  resetEstimateAndRestart(storyId: string) {
    return this.http.post<{ id: string }>(`/api/stories/${storyId}/reset-estimate-and-restart`, {});
  }
}

