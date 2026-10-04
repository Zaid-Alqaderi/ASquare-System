export type ApiStatus = "Live" | "In development";

export interface ApiService {
  id: string;
  name: string;
  baseUrl: string;
  version: string;
  status: ApiStatus;
  consumers: string[];
}
