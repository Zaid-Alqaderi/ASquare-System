import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function ServiceRequestPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="service-request" createRequest={createRequest} />;
}