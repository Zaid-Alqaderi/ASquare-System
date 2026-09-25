export type PendingProofCheck =
	| { kind: 'valid'; expiresAt: number }
	| { kind: 'expired' }
	| { kind: 'invalid' }
	| { kind: 'worker_auth_failed' }
	| { kind: 'unavailable' };
