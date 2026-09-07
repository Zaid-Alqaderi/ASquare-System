import express from 'express';
import { corsMiddleware } from '../presentation/http/middleware/cors.middleware';
import { authRoutes } from '../presentation/http/routes/auth.routes';
import { healthRoutes } from '../presentation/http/routes/health.routes';

export function createHttpApp() {
	const app = express();

	app.use(express.json());
	app.use(corsMiddleware);
	app.use(healthRoutes);
	app.use('/auth', authRoutes);

	return app;
}
