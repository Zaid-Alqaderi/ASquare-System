import { handleGatewayRequest, type GatewayBindings } from './routing/handle-request';

export default {
	fetch(request: Request, env: GatewayBindings): Promise<Response> {
		return handleGatewayRequest(request, env);
	},
} satisfies ExportedHandler<GatewayBindings>;
