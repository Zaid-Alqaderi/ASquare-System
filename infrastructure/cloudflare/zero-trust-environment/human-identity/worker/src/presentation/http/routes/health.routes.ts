import { Router } from 'express';
import type { Request, Response } from 'express';

export const healthRoutes = Router();

healthRoutes.get('/health', (_request: Request, response: Response) => {
	return response.status(200).json({
		status: 'healthy',
	});
});
