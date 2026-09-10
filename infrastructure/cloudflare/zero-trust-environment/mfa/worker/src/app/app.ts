import express from 'express';
import { challengeRoutes } from '../presentation/http/routes/challenge.routes';
import { frontendAssetRoutes } from '../presentation/http/controllers/frontend-assets.controller';
import { handoffRoutes } from '../presentation/http/routes/handoff.routes';
import { healthRoutes } from '../presentation/http/routes/health.routes';
import { mfaRoutes } from '../presentation/http/routes/mfa.routes';

export function createHttpApp() {
	const app = express();

	app.use(express.json());
	app.use(healthRoutes);
	app.use('/api/handoff', handoffRoutes);
	app.use('/mfa', mfaRoutes);
	app.use('/challenge', challengeRoutes);
	app.use('/_next', frontendAssetRoutes);

	return app;
}
