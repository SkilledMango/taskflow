import type { AuthResponse, TaskInput, TaskItem, TaskPriority, TaskStatus } from './types';

// In development, Vite proxies /api to the backend (see vite.config.ts).
// For a separately hosted build, set VITE_API_URL to the API origin.
const API_BASE = import.meta.env.VITE_API_URL ?? '';

const TOKEN_KEY = 'taskflow.token';
const EMAIL_KEY = 'taskflow.email';

export function getToken(): string | null {
  return localStorage.getItem(TOKEN_KEY);
}

export function getEmail(): string | null {
  return localStorage.getItem(EMAIL_KEY);
}

export function saveAuth(auth: AuthResponse): void {
  localStorage.setItem(TOKEN_KEY, auth.token);
  localStorage.setItem(EMAIL_KEY, auth.email);
}

export function clearAuth(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(EMAIL_KEY);
}

export class ApiError extends Error {
  status: number;

  constructor(status: number, message: string) {
    super(message);
    this.status = status;
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = getToken();
  const response = await fetch(`${API_BASE}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...init.headers,
    },
  });

  if (response.status === 204) {
    return undefined as T;
  }

  const body = await response.json().catch(() => null);

  if (!response.ok) {
    const message =
      (body && typeof body === 'object' && 'message' in body && String(body.message)) ||
      `Request failed (${response.status})`;
    throw new ApiError(response.status, message);
  }

  return body as T;
}

export const api = {
  register(email: string, password: string): Promise<AuthResponse> {
    return request<AuthResponse>('/api/auth/register', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
  },

  login(email: string, password: string): Promise<AuthResponse> {
    return request<AuthResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password }),
    });
  },

  listTasks(status?: TaskStatus, priority?: TaskPriority): Promise<TaskItem[]> {
    const params = new URLSearchParams();
    if (status) params.set('status', status);
    if (priority) params.set('priority', priority);
    const query = params.toString();
    return request<TaskItem[]>(`/api/tasks${query ? `?${query}` : ''}`);
  },

  createTask(input: TaskInput): Promise<TaskItem> {
    return request<TaskItem>('/api/tasks', {
      method: 'POST',
      body: JSON.stringify(input),
    });
  },

  updateTask(id: number, input: TaskInput): Promise<TaskItem> {
    return request<TaskItem>(`/api/tasks/${id}`, {
      method: 'PUT',
      body: JSON.stringify(input),
    });
  },

  deleteTask(id: number): Promise<void> {
    return request<void>(`/api/tasks/${id}`, { method: 'DELETE' });
  },
};
