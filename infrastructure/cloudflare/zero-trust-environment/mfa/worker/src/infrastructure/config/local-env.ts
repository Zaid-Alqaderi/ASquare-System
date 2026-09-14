import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

export function applyLocalEnv(fileName = '.dev.vars'): void {
	if (process.env.VITEST) {
		return;
	}

	try {
		const parsed = parseLocalEnvText(readFileSync(resolve(process.cwd(), fileName), 'utf8'));
		for (const [key, value] of parsed) {
			process.env[key] = value;
		}
	} catch {
		return;
	}
}

export function parseLocalEnvText(text: string): Map<string, string> {
	const values = new Map<string, string>();
	for (const raw of text.split(/\r?\n/)) {
		const line = raw.trim();
		if (line.length === 0 || line.startsWith('#')) {
			continue;
		}

		const separator = line.indexOf('=');
		if (separator <= 0) {
			continue;
		}

		const key = line.slice(0, separator).trim();
		if (key.length === 0) {
			continue;
		}

		values.set(key, unquote(line.slice(separator + 1).trim()));
	}

	return values;
}

function unquote(value: string): string {
	if (
		value.length >= 2 &&
		((value.startsWith('"') && value.endsWith('"')) || (value.startsWith("'") && value.endsWith("'")))
	) {
		return value.slice(1, -1);
	}

	return value;
}
