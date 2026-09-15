import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function EmployeesPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="employees" createRequest={createRequest} />;
}