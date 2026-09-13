function getBrowserLocalStorage(): Storage | null {
  if (typeof window === "undefined") {
    return null;
  }

  try {
    return window.localStorage;
  } catch {
    return null;
  }
}

export function save<T>(key: string, value: T): void {
  const storage = getBrowserLocalStorage();
  if (!storage) {
    return;
  }

  try {
    const serialized = JSON.stringify(value);
    if (serialized === undefined) {
      return;
    }
    storage.setItem(key, serialized);
  } catch {
    // Ignore quota, private-mode, and serialization failures.
  }
}

export function get<T>(key: string): T | null {
  const storage = getBrowserLocalStorage();
  if (!storage) {
    return null;
  }

  try {
    const raw = storage.getItem(key);
    if (raw === null) {
      return null;
    }

    try {
      return JSON.parse(raw) as T;
    } catch {
      return null;
    }
  } catch {
    return null;
  }
}

export function remove(key: string): void {
  const storage = getBrowserLocalStorage();
  if (!storage) {
    return;
  }

  try {
    storage.removeItem(key);
  } catch {
    // Ignore storage access failures.
  }
}

export function has(key: string): boolean {
  const storage = getBrowserLocalStorage();
  if (!storage) {
    return false;
  }

  try {
    return storage.getItem(key) !== null;
  } catch {
    return false;
  }
}

export function clear(): void {
  const storage = getBrowserLocalStorage();
  if (!storage) {
    return;
  }

  try {
    storage.clear();
  } catch {
    // Ignore storage access failures.
  }
}
