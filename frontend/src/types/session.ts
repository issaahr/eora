export interface UserSession {
  username: string;
  expiresAt: string;
  demoEnabled?: boolean;
}

export interface LoginRequest {
  username: string;
  password: string;
}
