export interface UserDto {
  id: string;
  fullName: string;
  email: string;
}

/** Register, login and refresh all answer with this shape. The refresh token is only ever in the HttpOnly cookie. */
export interface AuthResponse {
  user: UserDto;
  accessToken: string;
  tokenType: 'Bearer';
  expiresIn: number;
}

export interface RegisterRequest {
  fullName: string;
  email: string;
  password: string;
  confirmPassword: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}
