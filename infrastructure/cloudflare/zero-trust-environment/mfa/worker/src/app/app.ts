import express from 'express';
import { enrollmentRoutes } from '../presentation/http/routes/enrollment.routes';
import { handoffRoutes } from '../presentation/http/routes/handoff.routes';
import { healthRoutes } from '../presentation/http/routes/health.routes';
import { mfaRoutes } from '../presentation/http/routes/mfa.routes';

export function createHttpApp() {
	const app = express();

	app.use(express.json());
	app.use(express.urlencoded({ extended: false }));
	app.use('/api', healthRoutes);
	app.use('/api/handoff', handoffRoutes);
	app.use('/api/mfa', mfaRoutes);
	app.use('/api/enrollment', enrollmentRoutes);

	return app;
}
