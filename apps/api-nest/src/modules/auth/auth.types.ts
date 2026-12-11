// Bentuk pengguna terautentikasi yang menempel pada request setelah
// JwtAuthGuard lolos. Permission ikut di dalam token agar guard
// permission tidak perlu query database tiap request.
export interface AuthenticatedUser {
  id: string;
  email: string;
  fullName: string;
  roles: string[];
  permissions: string[];
}

export interface JwtPayload {
  sub: string;
  email: string;
  fullName: string;
  roles: string[];
  permissions: string[];
}

export interface AuthTokens {
  accessToken: string;
  refreshToken: string;
  tokenType: 'Bearer';
  user: AuthenticatedUser;
}
