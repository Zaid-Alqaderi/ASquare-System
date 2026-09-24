import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { cloudflareTest } from '@cloudflare/vitest-plugin';
import { defineConfig } from 'vitest/config';

const root = path.dirname(fileURLToPath(import.meta.url));
const src = path.resolve(root, 'src');

export default defineConfig({
	plugins: [
		cloudflareTest({
			wrangler: { configPath: './tests/wrangler.test.jsonc' },
		}),
	],
	resolve: {
		alias: {
			'@': src,
		},
	},
});
