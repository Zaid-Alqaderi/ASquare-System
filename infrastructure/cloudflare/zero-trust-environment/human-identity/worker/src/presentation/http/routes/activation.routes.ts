import { Router } from 'express';
import { completeActivationController } from '../controllers/complete-activation.controller';
import { validateActivationController } from '../controllers/validate-activation.controller';

export const activationRoutes = Router();

activationRoutes.post('/validate', validateActivationController);
activationRoutes.post('/complete', completeActivationController);
