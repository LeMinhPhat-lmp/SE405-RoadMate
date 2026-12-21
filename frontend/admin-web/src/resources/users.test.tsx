import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { MemoryRouter } from 'react-router-dom';
import {
  AdminContext,
  RecordContextProvider,
  ShowContextProvider,
  memoryStore,
  type ShowControllerResult,
} from 'react-admin';
import { UserShowContent } from './users';
import { createDataProvider } from '../providers/dataProvider';
import { viI18nProvider } from '../i18n/viI18nProvider';
import { roadmateLightTheme } from '../theme/roadmateTheme';
import type { AdminUserDetail, AdminUserSummary } from '../types/admin';

function renderUserShow(record: AdminUserSummary | AdminUserDetail, isFetching: boolean): string {
  const showContext = {
    record,
    isFetching,
    isLoading: false,
    isPending: false,
    isPaused: false,
    isPlaceholderData: false,
    error: null,
    defaultTitle: 'Chi tiết người dùng',
    resource: 'users',
    refetch: async () => ({}),
  } as unknown as ShowControllerResult;

  return renderToStaticMarkup(
    <MemoryRouter initialEntries={[`/users/${record.id}/show`]}>
      <AdminContext
        dataProvider={createDataProvider()}
        i18nProvider={viI18nProvider}
        store={memoryStore({ locale: 'vi' })}
        theme={roadmateLightTheme}
      >
        <ShowContextProvider value={showContext}>
          <RecordContextProvider value={record}>
            <UserShowContent />
          </RecordContextProvider>
        </ShowContextProvider>
      </AdminContext>
    </MemoryRouter>
  );
}

describe('UserShowContent', () => {
  const summaryRecord: AdminUserSummary = {
    id: 'user-1',
    firebaseUid: 'uid-1',
    name: 'Nguyen Van A',
    email: 'a@example.com',
    phone: '0901234567',
    role: 'user',
    isBanned: false,
    bannedAt: null,
    banReason: null,
    isDeleted: false,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: null,
  };

  it('renders without throwing when seeded with AdminUserSummary from list cache while getOne is fetching', () => {
    const html = renderUserShow(summaryRecord, true);
    expect(html).toContain('Nguyen Van A');
    expect(html).toContain('a@example.com');
    expect(html).toContain('MuiSkeleton-root');
  });

  it('renders fallback values without throwing when detail counts are missing and not fetching', () => {
    const html = renderUserShow(summaryRecord, false);
    expect(html).toContain('Nguyen Van A');
    expect(html).toContain('Chưa cập nhật');
  });

  it('renders full AdminUserDetail stats and vehicle metadata once loaded', () => {
    const detailRecord: AdminUserDetail = {
      ...summaryRecord,
      avatarUrl: null,
      vehicleType: 'Honda Winner X',
      plateNumber: '59A1-12345',
      bannedBy: null,
      tripCount: 12,
      groupCount: 3,
      alertCount: 1,
      commentCount: 45,
    };

    const html = renderUserShow(detailRecord, false);
    expect(html).toContain('Honda Winner X');
    expect(html).toContain('59A1-12345');
    expect(html).toContain('12');
    expect(html).toContain('45');
    expect(html).not.toContain('MuiSkeleton-root');
  });
});
