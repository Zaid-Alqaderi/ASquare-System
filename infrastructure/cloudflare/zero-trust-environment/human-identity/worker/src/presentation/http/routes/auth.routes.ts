import { Router } from 'express';
import { loginController } from '../controllers/login.controller';
import { forgotPasswordController } from '../controllers/forgot-password.controller';
import { sessionController } from '../controllers/session.controller';

export const authRoutes = Router();

authRoutes.get('/session', sessionController);
authRoutes.post('/login', loginController);
authRoutes.post('/forgot-password', forgotPasswordController);
