export function readSetCookie(response: Response, name: string): string | undefined {
	const headers = 'getSetCookie' in response.headers ? response.headers.getSetCookie() : [response.headers.get('set-cookie') ?? ''];
	return headers.find((header) => header.toLowerCase().startsWith(`${name.toLowerCase()}=`));
}

export function readCookieAttribute(setCookie: string, attribute: string): string | undefined {
	const parts = setCookie.split(';').map((part) => part.trim());
	if (attribute.toLowerCase() === 'httponly') {
		return parts.some((part) => part.toLowerCase() === 'httponly') ? 'true' : undefined;
	}

	const prefix = `${attribute.toLowerCase()}=`;
	const match = parts.find((part) => part.toLowerCase().startsWith(prefix));
	return match?.slice(attribute.length + 1);
}
