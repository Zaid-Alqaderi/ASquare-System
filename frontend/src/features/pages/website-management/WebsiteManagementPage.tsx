import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function WebsiteManagementPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="website-management" createRequest={createRequest} />;
}