import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function CareersPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="careers" createRequest={createRequest} />;
}