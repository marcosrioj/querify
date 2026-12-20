export type Provider = "mail" | "openai";
export type MailSettings = {
  topic: string | null;
  subscription: string | null;
  serviceAccount: string | null;
  triageEnabled: boolean;
  taskListId: string | null;
  zone: string;
};
export type MailStatus = MailSettings & {
  googleClientId: string | null;
  googleClientSecretSet: boolean;
  googleRedirectUri: string | null;
  pushOrigin: string | null;
  connected: boolean;
  email: string | null;
  pushConfigured: boolean;
  pushEndpoint?: string | null;
  pushEndpointChanged: boolean;
  lastPushUtc?: string | null;
  verificationRequestedUtc?: string | null;
  watching: boolean;
  watchExpiresUtc?: string;
  lastSyncUtc?: string;
  lastChecked: number;
  lastSkipped: number;
  lastIgnored: number;
  lastCreated: number;
  lastFailed: number;
  lastError?: string;
  failures: { messageId: string; failedUtc: string; code: string }[];
  canModify: boolean;
};
type SavedModel = { connected: boolean; model?: string; effort?: string };
export type AiProvider = "chatgpt" | "platform";
export type AiStatus = {
  provider: AiProvider | null;
  ready: boolean;
  problem?: string;
  chatGpt: SavedModel & {
    linked: boolean;
    email?: string;
    signIn: string;
    signInError?: string;
    planEnabled: boolean;
  };
  platform: SavedModel & { keyHint?: string };
  chatGptAvailable: boolean;
};
export type Model = { id: string; title: string; efforts: string[] };
export const aiLabels: Record<AiProvider, string> = {
  platform: "OpenAI Platform",
  chatgpt: "ChatGPT",
};
