import { Router } from 'express';
import { handoffController } from '../controllers/handoff.controller';
import { handoffCorsMiddleware } from '../middleware/cors.middleware';

export const handoffRoutes = Router();

handoffRoutes.use(handoffCorsMiddleware);
handoffRoutes.post('/', handoffController);
