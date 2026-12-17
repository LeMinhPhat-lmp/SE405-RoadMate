import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createAuthProvider } from './authProvider';
import { createDataProvider } from './dataProvider';
import { clearStoredSession, loadStoredSession, saveStoredSession } from '../lib/httpClient';

function installMemoryStorage() {
  const store = new Map<string, string>();
  Object.defineProperty(globalThis, 'localStorage', {
    configurable: true,
    value: {
      getItem: (key: string) => store.get(key) ?? null,
      setItem: (key: string, value: string) => store.set(key, value),
      removeItem: (key: string) => store.delete(key),
      clear: () => store.clear(),
    },
  });
}

function jsonResponse(payload: unknown, status = 200): Response {
  return new Response(status === 204 ? null : JSON.stringify(payload), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

describe('authProvider', () => {
  beforeEach(() => {
    installMemoryStorage();
    clearStoredSession();
  });

  it('logs in an admin via DevAuth and persists the session', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockResolvedValueOnce(
      jsonResponse({
        id: '11111111-1111-1111-1111-111111111111',
        name: 'RoadMate Admin',
        email: 'admin@dev.local',
        phone: null,
        avatarUrl: null,
        role: 'admin',
        isBanned: false,
      })
    );

    const provider = createAuthProvider(fetchMock);
    await provider.login({ mode: 'dev', uid: 'dev-admin', email: 'admin@dev.local', devRole: 'admin' });

    const [url, init] = fetchMock.mock.calls[0];
    expect(String(url)).toContain('/api/v1/auth/sync');
    expect((init?.headers as Record<string, string>)['X-Dev-Uid']).toBe('dev-admin');
    expect((init?.headers as Record<string, string>)['X-Dev-Role']).toBe('admin');

    const stored = loadStoredSession();
    expect(stored?.role).toBe('admin');
    await expect(provider.checkAuth({})).resolves.toBeUndefined();
    expect(await provider.getPermissions?.({})).toBe('admin');
  });

  it('rejects non-admin accounts and clears session', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockResolvedValueOnce(
      jsonResponse({
        id: '22222222-2222-2222-2222-222222222222',
        name: 'Regular Rider',
        email: 'rider@dev.local',
        phone: null,
        avatarUrl: null,
        role: 'user',
        isBanned: false,
      })
    );

    const provider = createAuthProvider(fetchMock);
    await expect(
      provider.login({ mode: 'dev', uid: 'rider-1', email: 'rider@dev.local' })
    ).rejects.toThrow(/quản trị viên/i);
    expect(loadStoredSession()).toBeNull();
  });

  it('clears session on 401 or USER_BANNED error', async () => {
    saveStoredSession({
      mode: 'dev',
      userId: '11111111-1111-1111-1111-111111111111',
      firebaseUid: 'dev-admin',
      name: 'Admin',
      email: 'admin@dev.local',
      avatarUrl: null,
      role: 'admin',
      devUid: 'dev-admin',
    });

    const provider = createAuthProvider();
    await expect(provider.checkError({ status: 403, body: { code: 'USER_BANNED' } })).rejects.toBeDefined();
    expect(loadStoredSession()).toBeNull();
  });
});

describe('dataProvider', () => {
  beforeEach(() => {
    installMemoryStorage();
    saveStoredSession({
      mode: 'dev',
      userId: '11111111-1111-1111-1111-111111111111',
      firebaseUid: 'dev-admin',
      name: 'Admin',
      email: 'admin@dev.local',
      avatarUrl: null,
      role: 'admin',
      devUid: 'dev-admin',
      devEmail: 'admin@dev.local',
    });
  });

  it('maps getList pagination, sorting, and search filters to backend query params', async () => {
    const fetchMock = vi.fn<typeof fetch>().mockResolvedValueOnce(
      jsonResponse({
        items: [{ id: 'u-1', name: 'An', role: 'user', isBanned: false }],
        total: 42,
        page: 2,
        perPage: 10,
      })
    );

    const provider = createDataProvider(fetchMock);
    const result = await provider.getList('users', {
      pagination: { page: 2, perPage: 10 },
      sort: { field: 'name', order: 'ASC' },
      filter: { q: 'an', role: 'user' },
    });

    const [url] = fetchMock.mock.calls[0];
    const parsedUrl = new URL(String(url), 'http://localhost');
    expect(parsedUrl.pathname).toBe('/api/v1/admin/users');
    expect(parsedUrl.searchParams.get('page')).toBe('2');
    expect(parsedUrl.searchParams.get('perPage')).toBe('10');
    expect(parsedUrl.searchParams.get('sortBy')).toBe('name');
    expect(parsedUrl.searchParams.get('sortOrder')).toBe('ASC');
    expect(parsedUrl.searchParams.get('search')).toBe('an');
    expect(parsedUrl.searchParams.get('role')).toBe('user');
    expect(result.total).toBe(42);
    expect(result.data).toHaveLength(1);
  });

  it('calls custom moderation endpoints and surfaces RFC 7807 ProblemDetails errors', async () => {
    const fetchMock = vi
      .fn<typeof fetch>()
      .mockResolvedValueOnce(jsonResponse({ id: 'u-2', role: 'admin' }))
      .mockResolvedValueOnce(
        jsonResponse(
          {
            title: 'Conflict',
            status: 409,
            code: 'CANNOT_DEMOTE_LAST_ADMIN',
            detail: 'Hệ thống phải còn ít nhất một quản trị viên đang hoạt động.',
          },
          409
        )
      );

    const provider = createDataProvider(fetchMock);
    const updated = await provider.updateUserRole('u-2', 'admin');
    expect(updated.role).toBe('admin');

    await expect(provider.updateUserRole('u-1', 'user')).rejects.toMatchObject({
      status: 409,
      message: 'Hệ thống phải còn ít nhất một quản trị viên đang hoạt động.',
    });
  });
});
