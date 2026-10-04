export interface RequestOptions {
  signal?: AbortSignal;
  method?: string;
  body?: BodyInit | null;
  headers?: HeadersInit;
}
