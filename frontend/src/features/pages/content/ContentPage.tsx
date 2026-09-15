import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function ContentPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="content" createRequest={createRequest} />;
}