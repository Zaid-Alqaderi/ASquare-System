export type CompleteChallengeInput = {
	proof: string;
	code: string;
};

export type CompleteChallengeResult =
	| { kind: 'SIGNED_IN'; accessToken: string; refreshToken: string }
	| { kind: 'INVALID_CODE' }
	| { kind: 'INVALID_PROOF' }
	| { kind: 'PENDING_MISSING' }
	| { kind: 'EXPIRED' }
	| { kind: 'WORKER_AUTH_FAILED' }
	| { kind: 'UNAVAILABLE' };

export type StandardHttpResponse =
	| {
			status: 200;
			body: {
				result: 'SIGNED_IN';
				accessToken: string;
				refreshToken: string;
			};
	  }
	| {
			status: number;
			body: {
				result: string;
				message: string;
			};
	  };
