import { SendJsonPostRequest } from "../client/api.client";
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
  signal,
}: MutateOptions<TRequest, TResponse>): Promise<TResponse> {
  const response = await SendJsonPostRequest(path, body, { signal });
  return parse(response.body, response.status);
}
