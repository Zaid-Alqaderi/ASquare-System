import { Router } from 'express';
import { challengeController } from '../controllers/challenge.controller';

export const challengeRoutes = Router();

challengeRoutes.get('/', challengeController);
