export function readBearerToken(authorization: string | undefined): string | undefined {
	if (!authorization) {
		return undefined;
	}

	const match = /^Bearer\s+(\S+)$/i.exec(authorization.trim());
	return match?.[1];
}
