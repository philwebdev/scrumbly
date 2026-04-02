import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActiveSessionDto, StoryDto, StoryTaskDto } from './dto';

@Injectable({ providedIn: 'root' })
export class StoriesApi {
  constructor(private readonly http: HttpClient) {}

  getById(storyId: string) {
    return this.http.get<StoryDto>(`/api/stories/${storyId}`);
  }

  list(teamId: string) {
    return this.http.get<StoryDto[]>(`/api/teams/${teamId}/stories`);
  }

  create(teamId: string, title: string, description: string | null) {
    return this.http.post(`/api/teams/${teamId}/stories`, { title, description });
  }

  update(
    teamId: string,
    storyId: string,
    patch: { title?: string | null; status?: string | null; assigneeUserId?: string | null; description?: string | null }
  ) {
    return this.http.patch(`/api/teams/${teamId}/stories/${storyId}`, patch);
  }

  getActivePokerSession(storyId: string) {
    return this.http.get<ActiveSessionDto>(`/api/stories/${storyId}/active-poker-session`);
  }

  listTasks(storyId: string) {
    return this.http.get<StoryTaskDto[]>(`/api/stories/${storyId}/tasks`);
  }

  createTask(storyId: string, title: string) {
    return this.http.post<StoryTaskDto>(`/api/stories/${storyId}/tasks`, { title });
  }

  updateTask(storyId: string, taskId: string, patch: { title?: string; isDone?: boolean; assigneeUserId?: string | null; sortOrder?: number }) {
    return this.http.patch(`/api/stories/${storyId}/tasks/${taskId}`, patch);
  }

  deleteTask(storyId: string, taskId: string) {
    return this.http.delete(`/api/stories/${storyId}/tasks/${taskId}`);
  }
}

