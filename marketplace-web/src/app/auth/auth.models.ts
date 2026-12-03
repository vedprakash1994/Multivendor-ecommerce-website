export interface AuthPayload {
  email: string;
  password: string;
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
  userId: string;
  email: string;
  role: string;
}

export interface CurrentUser {
  userId: string;
  email: string;
  role: string;
}
