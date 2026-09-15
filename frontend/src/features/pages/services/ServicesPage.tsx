import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function ServicesPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="services" createRequest={createRequest} />;
}