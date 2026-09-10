import { Router } from 'express';
import { proxyMfaFrontend } from '../../../infrastructure/frontend/mfa-frontend.proxy';

export async function frontendAssetController(request: Parameters<typeof proxyMfaFrontend>[0], response: Parameters<typeof proxyMfaFrontend>[1]) {
	await proxyMfaFrontend(request, response);
}

export const frontendAssetRoutes = Router();
frontendAssetRoutes.use(frontendAssetController);
