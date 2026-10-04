import {
  requestInternalJson,
  requestInternalJsonOrNotFound,
} from "@/shared/lib/api/client/api.client";
import type {
  InternalResourceGetOptions,
  InternalResourceGetByIdOptions,
  InternalResourceGetOrNullByIdOptions,
} from "@/shared/lib/api/types/resource.types";

export function createInternalResourceGet<T>({
  path,
  parse,
}: InternalResourceGetOptions<T>): (signal?: AbortSignal) => Promise<T> {
  return async (signal) => {
    const payload = await requestInternalJson(path, { signal });
    return parse(payload);
  };
}

export function createInternalResourceGetById<T>({
  pathForId,
  parse,
}: InternalResourceGetByIdOptions<T>): (
  id: string,
  signal?: AbortSignal,
) => Promise<T> {
  return async (id, signal) => {
    const payload = await requestInternalJson(pathForId(id), { signal });
    return parse(payload);
  };
}

export function createInternalResourceGetOrNullById<T>({
  pathForId,
  parse,
}: InternalResourceGetOrNullByIdOptions<T>): (
  id: string,
  signal?: AbortSignal,
) => Promise<T | null> {
  return async (id, signal) => {
    const payload = await requestInternalJsonOrNotFound(pathForId(id), {
      signal,
    });
    if (payload === null) {
      return null;
    }

    return parse(payload);
  };
}
