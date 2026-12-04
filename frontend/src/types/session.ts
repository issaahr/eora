export interface UserSession {
  username: string;
  expiresAt: string;
  demoEnabled?: boolean;
  personalLinkEnabled?: boolean;
  pluggyEnabled?: boolean;
  bankConfigurationUnavailable?: boolean;
}

export interface LoginRequest {
  username: string;
  password: string;
}
