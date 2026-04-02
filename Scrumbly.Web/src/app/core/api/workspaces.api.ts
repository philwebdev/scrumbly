import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { WorkspaceDto } from './dto';

@Injectable({ providedIn: 'root' })
export class WorkspacesApi {
  constructor(private readonly http: HttpClient) {}

  listMine() {
    return this.http.get<WorkspaceDto[]>('/api/my/workspaces');
  }

  listOwned() {
    return this.http.get<WorkspaceDto[]>('/api/workspaces');
  }

  create(name: string) {
    return this.http.post<WorkspaceDto>('/api/workspaces', { name });
  }

  update(workspaceId: string, name: string) {
    return this.http.patch(`/api/workspaces/${workspaceId}`, { name });
  }
}

