import { FeaturePage } from '@/features/dashboard/components/FeaturePage';
import type { PageFeatureProps } from '../types';

export function AdminAccountsPage({ createRequest = 0 }: PageFeatureProps) {
  return <FeaturePage page="admin-accounts" createRequest={createRequest} />;
}