import { postJson } from "../client/api.client";

interface JsonMutationOptions<TResponse> {
  path: string;
  parse: (payload: unknown, status: number) => TResponse;
}

export function createJsonMutation<TRequest, TResponse>({
  path,
  parse,
}: JsonMutationOptions<TResponse>) {
  return async function mutate(
    body: TRequest,
    options: { signal?: AbortSignal } = {},
  ) {
    const response = await postJson(path, body, options);
    return parse(response.body, response.status);
  };
}
