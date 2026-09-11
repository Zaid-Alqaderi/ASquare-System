export function getWorkerSecret(): string {
	const secret = process.env.WORKER_SECRET_KEY?.trim() ?? '';
	if (!secret) {
		throw new Error('WORKER_SECRET_KEY is not set');
	}

	return secret;
}
