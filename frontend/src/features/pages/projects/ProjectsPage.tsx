import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function ProjectsPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="projects" createRequest={createRequest} />;
}