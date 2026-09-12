import { SendJsonGetRequest, SendJsonPostRequest } from "../client/api.client";
import type { RequestOptions } from "../types/request.types";

interface MutateOptions<TRequest, TResponse> extends RequestOptions {
  path: string;
  body: TRequest;
  parse: (payload: unknown, status: number) => TResponse;
  signal?: AbortSignal;
}

export async function mutate<TRequest, TResponse>({
  path,
  body,
  parse,
  ...options
}: MutateOptions<TRequest, TResponse>): Promise<TResponse> {
  const response = await SendJsonPostRequest(path, body, options);
  return parse(response.body, response.status);
}

interface QueryOptions<TResponse> extends RequestOptions {
  path: string;
  parse: (payload: unknown, status: number) => TResponse;
  signal?: AbortSignal;
}

export async function query<TResponse>({
  path,
  parse,
  ...options
}: QueryOptions<TResponse>): Promise<TResponse> {
  const response = await SendJsonGetRequest(path, options);
  return parse(response.body, response.status);
}
