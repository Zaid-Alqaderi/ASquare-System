import { Router } from 'express';
import { completePasswordResetController } from '../controllers/complete-password-reset.controller';
import { validatePasswordResetController } from '../controllers/validate-password-reset.controller';

export const resetPasswordRoutes = Router();

resetPasswordRoutes.get('/validate', validatePasswordResetController);
resetPasswordRoutes.post('/complete', completePasswordResetController);
