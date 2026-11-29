export interface UserSession {
  username: string;
  expiresAt: string;
}

export interface LoginRequest {
  username: string;
  password: string;
}
