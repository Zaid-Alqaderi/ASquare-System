import { Router } from 'express';
import { completeEnrollmentController } from '../controllers/complete-enrollment.controller';
import { setupEnrollmentController } from '../controllers/setup-enrollment.controller';
import { validateEnrollmentController } from '../controllers/validate-enrollment.controller';

export const enrollmentRoutes = Router();

enrollmentRoutes.post('/validate', validateEnrollmentController);
enrollmentRoutes.post('/setup', setupEnrollmentController);
enrollmentRoutes.post('/complete', completeEnrollmentController);
