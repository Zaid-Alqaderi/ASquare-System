import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function VendorsPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="vendors" createRequest={createRequest} />;
}