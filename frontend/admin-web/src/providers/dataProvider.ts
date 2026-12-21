import type { DataProvider, RaRecord } from 'react-admin';
import { apiRequest } from '../lib/httpClient';
import type {
  AdminAlertSummary,
  AdminDashboardResponse,
  AdminGroupSummary,
  AdminTripSummary,
  AdminUserDetail,
  PagedAdminResponse,
  UserRole,
} from '../types/admin';

const RESOURCE_PATHS: Record<string, string> = {
  users: '/api/v1/admin/users',
  trips: '/api/v1/admin/trips',
  groups: '/api/v1/admin/groups',
  alerts: '/api/v1/admin/alerts',
  comments: '/api/v1/admin/comments',
  'audit-logs': '/api/v1/admin/audit-logs',
};

function resolveResourcePath(resource: string): string {
  const path = RESOURCE_PATHS[resource];
  if (!path) {
    throw new Error(`Unsupported admin resource: ${resource}`);
  }
  return path;
}

function buildQueryString(params: Record<string, unknown>): string {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === '') continue;
    search.set(key, String(value));
  }
  const encoded = search.toString();
  return encoded ? `?${encoded}` : '';
}

export interface RoadMateAdminDataProvider extends DataProvider {
  getDashboard: () => Promise<AdminDashboardResponse>;
  updateUserRole: (userId: string, role: UserRole) => Promise<AdminUserDetail>;
  banUser: (userId: string, reason?: string) => Promise<AdminUserDetail>;
  unbanUser: (userId: string) => Promise<AdminUserDetail>;
  unpublishTrip: (tripId: string, reason?: string) => Promise<AdminTripSummary>;
  restoreTrip: (tripId: string) => Promise<AdminTripSummary>;
  closeGroup: (groupId: string, reason?: string) => Promise<AdminGroupSummary>;
  restoreGroup: (groupId: string) => Promise<AdminGroupSummary>;
  resolveAlert: (alertId: string, status: 'resolved' | 'cancelled', note?: string) => Promise<AdminAlertSummary>;
  deleteWithReason: (resource: 'trips' | 'groups' | 'comments', id: string, reason?: string) => Promise<void>;
}

export function createDataProvider(fetchImpl: typeof fetch = globalThis.fetch): RoadMateAdminDataProvider {
  return {
    async getList<RecordType extends RaRecord = RaRecord>(
      resource: string,
      params: {
        pagination?: { page: number; perPage: number };
        sort?: { field: string; order: 'ASC' | 'DESC' };
        filter?: Record<string, unknown>;
      }
    ) {
      const basePath = resolveResourcePath(resource);
      const { q, ...restFilters } = (params.filter ?? {}) as Record<string, unknown>;
      const query = buildQueryString({
        page: params.pagination?.page ?? 1,
        perPage: params.pagination?.perPage ?? 25,
        sortBy: params.sort?.field,
        sortOrder: params.sort?.order ?? 'DESC',
        search: q ?? restFilters.search,
        ...restFilters,
      });

      const response = await apiRequest<PagedAdminResponse<RecordType>>(`${basePath}${query}`, { fetchImpl });
      return {
        data: response.items,
        total: response.total,
      };
    },

    async getOne<RecordType extends RaRecord = RaRecord>(resource: string, params: { id: string | number }) {
      const basePath = resolveResourcePath(resource);
      const data = await apiRequest<RecordType>(`${basePath}/${params.id}`, { fetchImpl });
      return { data };
    },

    async getMany<RecordType extends RaRecord = RaRecord>(resource: string, params: { ids: Array<string | number> }) {
      const basePath = resolveResourcePath(resource);
      const results = await Promise.all(
        params.ids.map((id) => apiRequest<RecordType>(`${basePath}/${id}`, { fetchImpl }))
      );
      return { data: results };
    },

    async getManyReference<RecordType extends RaRecord = RaRecord>(
      resource: string,
      params: {
        target: string;
        id: string | number;
        pagination: { page: number; perPage: number };
        sort: { field: string; order: 'ASC' | 'DESC' };
        filter: Record<string, unknown>;
      }
    ) {
      return this.getList<RecordType>(resource, {
        pagination: params.pagination,
        sort: params.sort,
        filter: { ...params.filter, [params.target]: params.id },
      });
    },

    async create(resource: string) {
      throw new Error(`Create is not supported for resource ${resource}`);
    },

    async update(resource: string) {
      throw new Error(`Generic update is not supported for resource ${resource}`);
    },

    async updateMany(resource: string) {
      throw new Error(`Batch update is not supported for resource ${resource}`);
    },

    async delete<RecordType extends RaRecord = RaRecord>(
      resource: string,
      params: { id: string | number; previousData?: RecordType }
    ) {
      const basePath = resolveResourcePath(resource);
      await apiRequest<void>(`${basePath}/${params.id}`, { method: 'DELETE', fetchImpl });
      return { data: (params.previousData ?? ({ id: params.id } as RecordType)) };
    },

    async deleteMany(resource: string, params: { ids: Array<string | number> }) {
      const basePath = resolveResourcePath(resource);
      await Promise.all(
        params.ids.map((id) => apiRequest<void>(`${basePath}/${id}`, { method: 'DELETE', fetchImpl }))
      );
      return { data: params.ids };
    },

    getDashboard() {
      return apiRequest<AdminDashboardResponse>('/api/v1/admin/dashboard', { fetchImpl });
    },

    updateUserRole(userId: string, role: UserRole) {
      return apiRequest<AdminUserDetail>(`/api/v1/admin/users/${userId}/role`, {
        method: 'PATCH',
        body: { role },
        fetchImpl,
      });
    },

    banUser(userId: string, reason?: string) {
      return apiRequest<AdminUserDetail>(`/api/v1/admin/users/${userId}/ban`, {
        method: 'POST',
        body: { reason: reason?.trim() || null },
        fetchImpl,
      });
    },

    unbanUser(userId: string) {
      return apiRequest<AdminUserDetail>(`/api/v1/admin/users/${userId}/unban`, {
        method: 'POST',
        fetchImpl,
      });
    },

    unpublishTrip(tripId: string, reason?: string) {
      return apiRequest<AdminTripSummary>(`/api/v1/admin/trips/${tripId}/unpublish`, {
        method: 'POST',
        body: { reason: reason?.trim() || null },
        fetchImpl,
      });
    },

    restoreTrip(tripId: string) {
      return apiRequest<AdminTripSummary>(`/api/v1/admin/trips/${tripId}/restore`, {
        method: 'POST',
        fetchImpl,
      });
    },

    closeGroup(groupId: string, reason?: string) {
      return apiRequest<AdminGroupSummary>(`/api/v1/admin/groups/${groupId}/close`, {
        method: 'POST',
        body: { reason: reason?.trim() || null },
        fetchImpl,
      });
    },

    restoreGroup(groupId: string) {
      return apiRequest<AdminGroupSummary>(`/api/v1/admin/groups/${groupId}/restore`, {
        method: 'POST',
        fetchImpl,
      });
    },

    resolveAlert(alertId: string, status: 'resolved' | 'cancelled', note?: string) {
      return apiRequest<AdminAlertSummary>(`/api/v1/admin/alerts/${alertId}/resolve`, {
        method: 'POST',
        body: { status, note: note?.trim() || null },
        fetchImpl,
      });
    },

    async deleteWithReason(resource: 'trips' | 'groups' | 'comments', id: string, reason?: string) {
      const basePath = resolveResourcePath(resource);
      const query = buildQueryString({ reason: reason?.trim() || undefined });
      await apiRequest<void>(`${basePath}/${id}${query}`, { method: 'DELETE', fetchImpl });
    },
  };
}

export const dataProvider = createDataProvider();
