import {
  requestInternalEmpty,
  requestInternalJson,
} from "@/shared/lib/api/client/api.client";

export interface InternalJsonMutationResponse {
  status: number;
  body: unknown;
}

interface InternalJsonMutationOptions<TResult> {
  path: string;
  method?: "POST" | "PUT" | "PATCH" | "DELETE";
  parse?: (payload: unknown) => TResult;
}

interface InternalJsonMutationByIdOptions<TResult> {
  pathForId: (id: string) => string;
  method?: "POST" | "PUT" | "PATCH" | "DELETE";
  parse?: (payload: unknown) => TResult;
}

export function createInternalJsonMutation<TBody, TResult = void>({
  path,
  method = "POST",
  parse,
}: InternalJsonMutationOptions<TResult>) {
  return async function mutate(
    body?: TBody,
    signal?: AbortSignal,
  ): Promise<TResult> {
    const payload = await requestInternalJson(path, {
      method,
      body:
        body === undefined
          ? undefined
          : JSON.stringify(body),
      signal,
    });

    if (parse) {
      return parse(payload);
    }

    return undefined as TResult;
  };
}

export function createInternalJsonMutationById<TBody, TResult = void>({
  pathForId,
  method = "POST",
  parse,
}: InternalJsonMutationByIdOptions<TResult>) {
  return async function mutate(
    id: string,
    body?: TBody,
    signal?: AbortSignal,
  ): Promise<TResult> {
    const payload = await requestInternalJson(pathForId(id), {
      method,
      body:
        body === undefined
          ? undefined
          : JSON.stringify(body),
      signal,
    });

    if (parse) {
      return parse(payload);
    }

    return undefined as TResult;
  };
}

export function createInternalEmptyMutationById({
  pathForId,
  method = "POST",
}: {
  pathForId: (id: string) => string;
  method?: "POST" | "PUT" | "PATCH" | "DELETE";
}) {
  return async function mutate(id: string, signal?: AbortSignal): Promise<void> {
    await requestInternalEmpty(pathForId(id), { method, signal });
  };
}

export function createInternalEmptyMutation({
  path,
  method = "POST",
}: {
  path: string;
  method?: "POST" | "PUT" | "PATCH" | "DELETE";
}) {
  return async function mutate(signal?: AbortSignal): Promise<void> {
    await requestInternalEmpty(path, { method, signal });
  };
}
