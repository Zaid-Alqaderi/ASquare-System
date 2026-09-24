import express from 'express';
import { corsMiddleware } from '../presentation/http/middleware/cors.middleware';
import { activationRoutes } from '../presentation/http/routes/activation.routes';
import { authRoutes } from '../presentation/http/routes/auth.routes';
import { healthRoutes } from '../presentation/http/routes/health.routes';
import { resetPasswordRoutes } from '../presentation/http/routes/reset-password.routes';

export function createHttpApp() {
	const app = express();

	app.use(express.json());
	app.use(corsMiddleware);
	app.use('/api', healthRoutes);
	app.use('/api/auth', authRoutes);
	app.use('/api/activation', activationRoutes);
	app.use('/api/reset-password', resetPasswordRoutes);

	return app;
}
