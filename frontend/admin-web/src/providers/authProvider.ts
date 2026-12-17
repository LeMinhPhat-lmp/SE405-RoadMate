import type { AuthProvider } from 'react-admin';
import {
  apiRequest,
  clearStoredSession,
  loadStoredSession,
  saveStoredSession,
} from '../lib/httpClient';
import { firebaseSignIn, firebaseSignOut } from '../lib/firebase';
import type { AdminSession, UserProfileResponse } from '../types/admin';

export interface LoginParams {
  mode: 'dev' | 'firebase';
  uid?: string;
  email?: string;
  password?: string;
  devRole?: string;
}

export function createAuthProvider(fetchImpl: typeof fetch = globalThis.fetch): AuthProvider {
  return {
    async login(params: LoginParams) {
      let authHeadersSession: Partial<AdminSession>;
      let firebaseUid: string;
      let email: string | null = null;

      if (params.mode === 'dev') {
        const uid = params.uid?.trim() || 'dev-admin';
        const devEmail = params.email?.trim() || 'admin@dev.local';
        firebaseUid = uid;
        email = devEmail;
        authHeadersSession = {
          mode: 'dev',
          devUid: uid,
          devEmail,
          devRole: params.devRole?.trim() || undefined,
        };
      } else {
        if (!params.email?.trim() || !params.password) {
          throw new Error('Vui lòng nhập email và mật khẩu Firebase.');
        }
        const signedIn = await firebaseSignIn(params.email.trim(), params.password);
        firebaseUid = signedIn.uid;
        email = signedIn.email;
        authHeadersSession = {
          mode: 'firebase',
          idToken: signedIn.idToken,
        };
      }

      const profile = await apiRequest<UserProfileResponse>('/api/v1/auth/sync', {
        method: 'POST',
        body: { name: params.mode === 'dev' ? 'RoadMate Admin' : undefined },
        sessionOverride: authHeadersSession,
        fetchImpl,
      });

      if (profile.isBanned) {
        clearStoredSession();
        throw new Error('Tài khoản này đã bị khóa.');
      }

      if (profile.role !== 'admin') {
        clearStoredSession();
        if (params.mode === 'firebase') {
          await firebaseSignOut();
        }
        throw new Error('Tài khoản này không có quyền quản trị viên (admin).');
      }

      const session: AdminSession = {
        mode: params.mode,
        userId: profile.id,
        firebaseUid,
        name: profile.name,
        email: profile.email ?? email,
        avatarUrl: profile.avatarUrl,
        role: profile.role,
        devUid: authHeadersSession.devUid,
        devEmail: authHeadersSession.devEmail,
        devRole: authHeadersSession.devRole,
        idToken: authHeadersSession.idToken,
      };
      saveStoredSession(session);
    },

    async logout() {
      const current = loadStoredSession();
      clearStoredSession();
      if (current?.mode === 'firebase') {
        await firebaseSignOut();
      }
    },

    async checkAuth() {
      const session = loadStoredSession();
      if (!session || session.role !== 'admin') {
        throw new Error('Unauthenticated');
      }
    },

    async checkError(error: { status?: number; body?: { code?: string } }) {
      const status = error?.status;
      if (status === 401) {
        clearStoredSession();
        throw error;
      }
      if (status === 403 && error?.body?.code === 'USER_BANNED') {
        clearStoredSession();
        throw error;
      }
    },

    async getIdentity() {
      const session = loadStoredSession();
      if (!session) {
        throw new Error('No active admin session');
      }
      return {
        id: session.userId,
        fullName: session.name,
        avatar: session.avatarUrl ?? undefined,
        email: session.email,
        mode: session.mode,
        role: session.role,
      };
    },

    async getPermissions() {
      const session = loadStoredSession();
      return session?.role ?? null;
    },
  };
}

export const authProvider = createAuthProvider();
