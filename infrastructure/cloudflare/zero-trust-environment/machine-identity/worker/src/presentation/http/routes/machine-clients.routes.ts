import { Router } from 'express';
import { authenticateMachineClientController } from '../controllers/authenticate-machine-client.controller';

export const machineClientsRoutes = Router();

machineClientsRoutes.post('/authenticate', authenticateMachineClientController);
