import { describe, expect, it } from 'vitest';
import {
	isHumanIdentityApiPath,
	isMachineIdentityPath,
	isMfaApiPath,
	selectHumanIdentityTarget,
	selectMfaTarget,
} from '../src/routing/path-rules';

describe('Human Identity path rules', () => {
	it('routes /api and /api/* to the API worker', () => {
		expect(selectHumanIdentityTarget('/api')).toBe('api');
		expect(selectHumanIdentityTarget('/api/health')).toBe('api');
		expect(selectHumanIdentityTarget('/api/auth/session')).toBe('api');
		expect(selectHumanIdentityTarget('/api/auth/login')).toBe('api');
		expect(selectHumanIdentityTarget('/api/auth/forgot-password')).toBe('api');
		expect(selectHumanIdentityTarget('/api/activation/validate')).toBe('api');
		expect(selectHumanIdentityTarget('/api/activation/complete')).toBe('api');
		expect(selectHumanIdentityTarget('/api/reset-password/validate')).toBe('api');
		expect(selectHumanIdentityTarget('/api/reset-password/complete')).toBe('api');
		expect(isHumanIdentityApiPath('/api/anything')).toBe(true);
	});

	it('routes non-/api paths to the frontend worker', () => {
		expect(selectHumanIdentityTarget('/login')).toBe('frontend');
		expect(selectHumanIdentityTarget('/activate')).toBe('frontend');
		expect(selectHumanIdentityTarget('/forgot-password')).toBe('frontend');
		expect(selectHumanIdentityTarget('/reset-password')).toBe('frontend');
		expect(selectHumanIdentityTarget('/auth/login')).toBe('frontend');
		expect(selectHumanIdentityTarget('/_next/static/chunk.js')).toBe('frontend');
	});
});

describe('MFA path rules', () => {
	it('routes /api and /api/* to the MFA API worker', () => {
		expect(selectMfaTarget('/api')).toBe('api');
		expect(selectMfaTarget('/api/health')).toBe('api');
		expect(selectMfaTarget('/api/mfa/challenges/complete')).toBe('api');
		expect(selectMfaTarget('/api/handoff')).toBe('api');
		expect(isMfaApiPath('/api/anything')).toBe(true);
	});

	it('routes non-/api paths to the MFA frontend worker', () => {
		expect(selectMfaTarget('/challenge')).toBe('frontend');
		expect(selectMfaTarget('/enrollment')).toBe('frontend');
		expect(selectMfaTarget('/_next/static/chunk.js')).toBe('frontend');
		expect(selectMfaTarget('/api-docs')).toBe('frontend');
	});
});

describe('Machine Identity path rules', () => {
	it('matches /machine-clients and nested paths', () => {
		expect(isMachineIdentityPath('/machine-clients')).toBe(true);
		expect(isMachineIdentityPath('/machine-clients/authenticate')).toBe(true);
		expect(isMachineIdentityPath('/machine-clients/authenticate/')).toBe(true);
	});

	it('rejects unrelated api host paths', () => {
		expect(isMachineIdentityPath('/health')).toBe(false);
		expect(isMachineIdentityPath('/api/v1/me')).toBe(false);
		expect(isMachineIdentityPath('/machine-client')).toBe(false);
		expect(isMachineIdentityPath('/machine-clients-extra')).toBe(false);
	});
});
