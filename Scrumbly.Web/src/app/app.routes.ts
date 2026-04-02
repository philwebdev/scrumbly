import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { LoginPageComponent } from './pages/login/login-page.component';
import { WorkspacesPageComponent } from './pages/workspaces/workspaces-page.component';
import { TeamsPageComponent } from './pages/teams/teams-page.component';
import { StoriesPageComponent } from './pages/stories/stories-page.component';
import { PokerSessionPageComponent } from './pages/poker/poker-session-page.component';
import { TeamPageComponent } from './pages/team/team-page.component';
import { ChangePasswordPageComponent } from './pages/change-password/change-password-page.component';
import { AppShellComponent } from './layout/app-shell.component';

export const routes: Routes = [
  { path: 'login', component: LoginPageComponent },
  {
    path: '',
    component: AppShellComponent,
    canActivate: [authGuard],
    children: [
      { path: 'workspaces', component: WorkspacesPageComponent },
      { path: 'change-password', component: ChangePasswordPageComponent },
      { path: 'workspaces/:workspaceId/teams', component: TeamsPageComponent },
      { path: 'workspaces/:workspaceId/teams/:teamId', component: TeamPageComponent },
      { path: 'teams/:teamId/stories', component: StoriesPageComponent },
      { path: 'teams/:teamId/poker-sessions/:sessionId', component: PokerSessionPageComponent },
      { path: '', pathMatch: 'full', redirectTo: 'workspaces' },
      { path: '**', redirectTo: 'workspaces' },
    ],
  },
];
