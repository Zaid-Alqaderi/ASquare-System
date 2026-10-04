export function forwardRequest(worker: Fetcher, request: Request): Promise<Response> {
	return worker.fetch(request);
}
