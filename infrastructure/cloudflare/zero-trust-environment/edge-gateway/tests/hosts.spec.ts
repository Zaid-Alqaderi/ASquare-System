import { describe, expect, it } from 'vitest';
import {
	PUBLIC_HOSTS,
	WORKER_INTENDED_PUBLIC_HOSTNAME,
	normalizeHost,
	resolvePublicHost,
} from '../src/config/hosts';

describe('host resolution', () => {
	it('normalizes host headers with ports', () => {
		expect(normalizeHost('Human-Identity.a-square.org:443')).toBe('human-identity.a-square.org');
	});

	it('resolves known public hosts', () => {
		expect(resolvePublicHost('mfa.a-square.org')).toBe(PUBLIC_HOSTS.mfa);
		expect(resolvePublicHost('unknown.example')).toBeNull();
	});

	it('maps each private Worker to its intended public hostname', () => {
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-human-identity-frontend']).toBe(
			PUBLIC_HOSTS.humanIdentity,
		);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-human-identity-api']).toBe(
			PUBLIC_HOSTS.humanIdentity,
		);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-mfa-frontend']).toBe(PUBLIC_HOSTS.mfa);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-mfa-api']).toBe(PUBLIC_HOSTS.mfa);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-machine-identity-api']).toBe(PUBLIC_HOSTS.api);
	});
});
