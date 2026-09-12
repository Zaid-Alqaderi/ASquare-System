import express from 'express';
import { challengeRoutes } from '../presentation/http/routes/challenge.routes';
import { enrollmentRoutes } from '../presentation/http/routes/enrollment.routes';
import { frontendAssetRoutes } from '../presentation/http/controllers/frontend-assets.controller';
import { handoffRoutes } from '../presentation/http/routes/handoff.routes';
import { healthRoutes } from '../presentation/http/routes/health.routes';
import { mfaRoutes } from '../presentation/http/routes/mfa.routes';

export function createHttpApp() {
	const app = express();

	app.use(express.json());
	app.use(express.urlencoded({ extended: false }));
	app.use(healthRoutes);
	app.use('/api/handoff', handoffRoutes);
	app.use('/mfa', mfaRoutes);
	app.use('/challenge', challengeRoutes);
	app.use('/enrollment', enrollmentRoutes);
	app.use('/_next', frontendAssetRoutes);

	return app;
}
