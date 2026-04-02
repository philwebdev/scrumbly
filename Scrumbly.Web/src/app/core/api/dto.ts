export type WorkspaceDto = { id: string; name: string };

export type TeamDto = { id: string; workspaceId: string; name: string };

export type TeamMemberDto = { userId: string; username: string | null; role: string };

export type MyTeamMembershipDto = { teamId: string; role: string };

export type TeamSettingsDto = {
  teamId: string;
  deckType: string;
  deckValuesJson: string;
  selfAssignStories: boolean;
  devCanEditTitle: boolean;
  devCanEditDescription: boolean;
  devCanEditStatus: boolean;
};

export type StoryDto = {
  id: string;
  teamId: string;
  title: string;
  description: string | null;
  status: string;
  estimateValue: string | null;
  assigneeUserId?: string | null;
};

export type StoryTaskDto = {
  id: string;
  storyId: string;
  title: string;
  isDone: boolean;
  assigneeUserId: string | null;
  sortOrder: number;
};

export type ActiveSessionDto = { sessionId: string | null; state: string | null };

export type VoteDto = { userId: string; value: string | null; votedAt: string };
export type SessionDetailsDto = { id: string; storyId: string; state: string; votes: VoteDto[]; deckValues: string[] };

