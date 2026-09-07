import { Router } from 'express';
import { loginController } from '../controllers/login.controller';
import { forgotPasswordController } from '../controllers/forgot-password.controller';

export const authRoutes = Router();

authRoutes.post('/login', loginController);
authRoutes.post('/forgot-password', forgotPasswordController);
