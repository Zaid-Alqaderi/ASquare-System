import { Router } from 'express';
import { completeChallengeController } from '../controllers/complete-challenge.controller';

export const mfaRoutes = Router();

mfaRoutes.post('/challenges/complete', completeChallengeController);
