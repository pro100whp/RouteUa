// Типи DTO, які повертає API (дзеркало класів з RouteUa.Application/Dtos).

export interface CurrentUser {
  id: number;
  login: string;
  fullName: string;
  role: string;
  roleName: string;
  businessId: number | null;
  businessName: string | null;
  courierId: number | null;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: CurrentUser;
}

export interface DatabaseHealth {
  status: string;
  ordersCount: number | null;
  error: string | null;
}
