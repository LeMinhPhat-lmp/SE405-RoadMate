import { HttpError } from 'react-admin';
import type { AdminSession } from '../types/admin';
import { getFreshFirebaseToken } from './firebase';

export const SESSION_STORAGE_KEY = 'roadmate_admin_session';

export function getApiBaseUrl(): string {
  const configured = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.trim();
  if (!configured) return '';
  return configured.replace(/\/+$/, '');
}

export function loadStoredSession(): AdminSession | null {
  try {
    const raw = globalThis.localStorage?.getItem(SESSION_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as AdminSession;
    if (!parsed?.mode || !parsed?.userId) return null;
    return parsed;
  } catch {
    return null;
  }
}

export function saveStoredSession(session: AdminSession): void {
  globalThis.localStorage?.setItem(SESSION_STORAGE_KEY, JSON.stringify(session));
}

export function clearStoredSession(): void {
  globalThis.localStorage?.removeItem(SESSION_STORAGE_KEY);
}

export async function buildAuthHeaders(sessionOverride?: Partial<AdminSession> | null): Promise<Record<string, string>> {
  const session = sessionOverride ?? loadStoredSession();
  const headers: Record<string, string> = {
    Accept: 'application/json',
  };

  if (!session) return headers;

  if (session.mode === 'dev') {
    if (session.devUid) headers['X-Dev-Uid'] = session.devUid;
    if (session.devEmail) headers['X-Dev-Email'] = session.devEmail;
    if (session.devRole) headers['X-Dev-Role'] = session.devRole;
    return headers;
  }

  const freshToken = (await getFreshFirebaseToken()) ?? session.idToken;
  if (freshToken) {
    headers.Authorization = `Bearer ${freshToken}`;
  }
  return headers;
}

export interface ApiRequestOptions {
  method?: string;
  body?: unknown;
  sessionOverride?: Partial<AdminSession> | null;
  fetchImpl?: typeof fetch;
}

export async function apiRequest<T>(path: string, options: ApiRequestOptions = {}): Promise<T> {
  const { method = 'GET', body, sessionOverride, fetchImpl = globalThis.fetch } = options;
  const headers = await buildAuthHeaders(sessionOverride);
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  const url = `${getApiBaseUrl()}${path}`;
  const response = await fetchImpl(url, {
    method,
    headers,
    body: body !== undefined ? JSON.stringify(body) : undefined,
  });

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  let parsed: unknown = null;
  if (text) {
    try {
      parsed = JSON.parse(text);
    } catch {
      parsed = text;
    }
  }

  if (!response.ok) {
    const problem = (parsed && typeof parsed === 'object' ? parsed : {}) as {
      detail?: string;
      title?: string;
      code?: string;
      message?: string;
    };
    const message =
      problem.detail ||
      problem.message ||
      problem.title ||
      `Request failed with status ${response.status}`;
    throw new HttpError(message, response.status, problem);
  }

  return parsed as T;
}
