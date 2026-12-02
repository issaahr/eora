export interface UserSession {
  username: string;
  expiresAt: string;
  demoEnabled?: boolean;
  pluggyEnabled?: boolean;
}

export interface LoginRequest {
  username: string;
  password: string;
}
