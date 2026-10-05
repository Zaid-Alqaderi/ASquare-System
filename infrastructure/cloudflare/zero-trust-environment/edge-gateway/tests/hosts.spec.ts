import { describe, expect, it } from 'vitest';
import {
	PUBLIC_HOSTS,
	SHARED_API_HOST,
	TUNNEL_HOSTS,
	WORKER_INTENDED_PUBLIC_HOSTNAME,
	isSharedApiHost,
	normalizeHost,
	resolvePublicHost,
} from '../src/config/hosts';

describe('host resolution', () => {
	it('normalizes host headers with ports', () => {
		expect(normalizeHost('Human-Identity.a-square.org:443')).toBe('human-identity.a-square.org');
	});

	it('resolves gateway public hosts only', () => {
		expect(resolvePublicHost('mfa.a-square.org')).toBe(PUBLIC_HOSTS.mfa);
		expect(resolvePublicHost('human-identity.a-square.org')).toBe(PUBLIC_HOSTS.humanIdentity);
		expect(resolvePublicHost(TUNNEL_HOSTS.app)).toBeNull();
		expect(resolvePublicHost(TUNNEL_HOSTS.api)).toBeNull();
		expect(resolvePublicHost('unknown.example')).toBeNull();
	});

	it('recognizes the shared api hostname used for Machine Identity path routes', () => {
		expect(isSharedApiHost('api.a-square.org')).toBe(true);
		expect(isSharedApiHost('API.a-square.org:443')).toBe(true);
		expect(isSharedApiHost(TUNNEL_HOSTS.app)).toBe(false);
		expect(SHARED_API_HOST).toBe(TUNNEL_HOSTS.api);
	});

	it('maps each gateway-fronted private Worker to its intended public hostname', () => {
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-human-identity-frontend']).toBe(
			PUBLIC_HOSTS.humanIdentity,
		);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-human-identity-api']).toBe(
			PUBLIC_HOSTS.humanIdentity,
		);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-mfa-frontend']).toBe(PUBLIC_HOSTS.mfa);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-mfa-api']).toBe(PUBLIC_HOSTS.mfa);
		expect(WORKER_INTENDED_PUBLIC_HOSTNAME['asquare-machine-identity-api']).toBe(SHARED_API_HOST);
	});
});
