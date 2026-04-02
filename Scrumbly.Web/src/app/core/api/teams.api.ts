import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { TeamDto, TeamMemberDto, TeamSettingsDto, WorkspaceDto, MyTeamMembershipDto } from './dto';

@Injectable({ providedIn: 'root' })
export class TeamsApi {
  constructor(private readonly http: HttpClient) {}

  listMyWorkspaces() {
    return this.http.get<WorkspaceDto[]>('/api/my/workspaces');
  }

  listTeams(workspaceId: string) {
    return this.http.get<TeamDto[]>(`/api/workspaces/${workspaceId}/teams`);
  }

  createTeam(workspaceId: string, name: string) {
    return this.http.post(`/api/workspaces/${workspaceId}/teams`, { name });
  }

  updateTeam(teamId: string, name: string) {
    return this.http.patch(`/api/teams/${teamId}`, { name });
  }

  getMyMembership(teamId: string) {
    return this.http.get<MyTeamMembershipDto>(`/api/teams/${teamId}/me`);
  }

  listMembers(teamId: string) {
    return this.http.get<TeamMemberDto[]>(`/api/teams/${teamId}/members`);
  }

  inviteMember(teamId: string, username: string, role: string) {
    return this.http.post<{ temporaryPassword: string | null }>(`/api/teams/${teamId}/members/invite`, { username, role });
  }

  updateMemberRole(teamId: string, userId: string, role: string) {
    return this.http.put(`/api/teams/${teamId}/members/${encodeURIComponent(userId)}/role`, { role });
  }

  removeMember(teamId: string, userId: string) {
    return this.http.delete(`/api/teams/${teamId}/members/${encodeURIComponent(userId)}`);
  }

  getSettings(teamId: string) {
    return this.http.get<TeamSettingsDto>(`/api/teams/${teamId}/settings`);
  }

  updateDeck(teamId: string, deckType: string, deckValuesJson: string) {
    return this.http.put(`/api/teams/${teamId}/settings/deck`, { deckType, deckValuesJson });
  }

  updateTeamConfiguration(
    teamId: string,
    body: {
      selfAssignStories: boolean;
      devCanEditTitle: boolean;
      devCanEditDescription: boolean;
      devCanEditStatus: boolean;
    }
  ) {
    return this.http.put(`/api/teams/${teamId}/configuration`, body);
  }
}

