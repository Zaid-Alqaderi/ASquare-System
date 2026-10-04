import { describe, expect, it } from 'vitest';
import { parseLocalEnvText } from '../../src/infrastructure/config/local-env';

describe('parseLocalEnvText', () => {
	it('reads keys and ignores comments and blanks', () => {
		const parsed = parseLocalEnvText(`
# comment
WORKER_NAME=mfa-worker

WORKER_SECRET_KEY=local-secret
BACKEND_BASE_URL="http://127.0.0.1:8080"
`);
		expect(parsed.get('WORKER_NAME')).toBe('mfa-worker');
		expect(parsed.get('WORKER_SECRET_KEY')).toBe('local-secret');
		expect(parsed.get('BACKEND_BASE_URL')).toBe('http://127.0.0.1:8080');
		expect(parsed.has('# comment')).toBe(false);
	});
});
