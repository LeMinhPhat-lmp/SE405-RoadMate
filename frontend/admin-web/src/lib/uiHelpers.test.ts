import { describe, expect, it, vi } from 'vitest';
import {
  beginGlobalBusy,
  emitGlobalRefresh,
  getGlobalBusyCount,
  subscribeGlobalBusy,
  subscribeGlobalRefresh,
} from './refreshBus';
import { translateViOverride } from '../i18n/viMessages';

describe('refreshBus', () => {
  it('notifies subscribers on global refresh and cleans up on unsubscribe', () => {
    const listener = vi.fn();
    const unsub = subscribeGlobalRefresh(listener);

    emitGlobalRefresh();
    expect(listener).toHaveBeenCalledTimes(1);

    unsub();
    emitGlobalRefresh();
    expect(listener).toHaveBeenCalledTimes(1);
  });

  it('tracks concurrent busy operations accurately and is idempotent on end', () => {
    const seen: number[] = [];
    const unsub = subscribeGlobalBusy((count) => seen.push(count));

    const endA = beginGlobalBusy();
    const endB = beginGlobalBusy();
    expect(getGlobalBusyCount()).toBe(2);

    endA();
    endA(); // duplicate call should not decrement twice
    expect(getGlobalBusyCount()).toBe(1);

    endB();
    expect(getGlobalBusyCount()).toBe(0);
    expect(seen).toEqual([0, 1, 2, 1, 0]);
    unsub();
  });
});

describe('viMessages', () => {
  it('translates React Admin chrome into Vietnamese with interpolation', () => {
    expect(translateViOverride('ra.action.refresh')).toBe('Làm mới dữ liệu');
    expect(
      translateViOverride('ra.navigation.page_range_info', {
        offsetBegin: 1,
        offsetEnd: 25,
        total: 100,
      })
    ).toBe('1–25 / 100');
    expect(translateViOverride('ra.unknown.key')).toBeNull();
  });
});
