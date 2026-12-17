type Listener = () => void;
type BusyListener = (busyCount: number) => void;

const refreshListeners = new Set<Listener>();
const busyListeners = new Set<BusyListener>();
let activeBusyCount = 0;

export function subscribeGlobalRefresh(listener: Listener): () => void {
  refreshListeners.add(listener);
  return () => {
    refreshListeners.delete(listener);
  };
}

export function emitGlobalRefresh(): void {
  for (const listener of refreshListeners) {
    listener();
  }
}

export function beginGlobalBusy(): () => void {
  activeBusyCount += 1;
  for (const listener of busyListeners) {
    listener(activeBusyCount);
  }
  let ended = false;
  return () => {
    if (ended) return;
    ended = true;
    activeBusyCount = Math.max(0, activeBusyCount - 1);
    for (const listener of busyListeners) {
      listener(activeBusyCount);
    }
  };
}

export function subscribeGlobalBusy(listener: BusyListener): () => void {
  busyListeners.add(listener);
  listener(activeBusyCount);
  return () => {
    busyListeners.delete(listener);
  };
}

export function getGlobalBusyCount(): number {
  return activeBusyCount;
}
