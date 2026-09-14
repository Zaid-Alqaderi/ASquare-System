import express from 'express';
import { machineClientsRoutes } from './routes/machine-clients.routes';

export function createHttpApp() {
	const app = express();

	app.use(express.json());

	app.get('/health', (_request, response) => {
		response.status(200).json({
			status: 'healthy',
		});
	});

	app.use('/machine-clients', machineClientsRoutes);

	return app;
}
