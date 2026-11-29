export interface OwnerSession {
  username: string;
  expiresAt: string;
}

export interface LoginRequest {
  username: string;
  password: string;
}
