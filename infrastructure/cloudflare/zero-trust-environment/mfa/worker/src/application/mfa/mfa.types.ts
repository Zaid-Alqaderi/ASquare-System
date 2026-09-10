export type CompleteChallengeInput = {
	proof: string;
	code: string;
};

export type CompleteChallengeResult =
	| { kind: 'SIGNED_IN' }
	| { kind: 'INVALID_CODE' }
	| { kind: 'INVALID_PROOF' }
	| { kind: 'UNAVAILABLE' };

export type StandardHttpResponse =
	| {
			status: 200;
			body: {
				result: 'SIGNED_IN';
			};
	  }
	| {
			status: number;
			body: {
				result: string;
				message: string;
			};
	  };
