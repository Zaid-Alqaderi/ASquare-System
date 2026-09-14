import { httpServerHandler } from 'cloudflare:node';
import { createHttpApp } from './app/app';
import { applyLocalEnv } from './infrastructure/config/local-env';

applyLocalEnv();

const app = createHttpApp();
app.listen(3000);

const nodeHandler = httpServerHandler({ port: 3000 });
const handleNodeFetch = nodeHandler.fetch?.bind(nodeHandler);

export default {
	fetch(request: Request, env: Env, ctx: ExecutionContext) {
		if (!handleNodeFetch) {
			return new Response(null, { status: 500 });
		}

		return handleNodeFetch(request, env, ctx);
	},
} satisfies ExportedHandler<Env>;
