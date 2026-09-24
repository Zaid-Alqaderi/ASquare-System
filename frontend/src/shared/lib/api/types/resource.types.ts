export interface InternalResourceGetOptions<T> {
  path: string;
  parse: (payload: unknown) => T;
}

export interface InternalResourceGetByIdOptions<T> {
  pathForId: (id: string) => string;
  parse: (payload: unknown) => T;
}

export interface InternalResourceGetOrNullByIdOptions<T> {
  pathForId: (id: string) => string;
  parse: (payload: unknown) => T;
}
