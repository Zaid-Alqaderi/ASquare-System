import { ProfilesPanel } from "@/features/people/components/ProfilesPanel/ProfilesPanel";

// Live directory: GET /api/v1/profiles with self/CEO edit (rowVersion, 409 handling) - see ProfilesPanel.
export default function Employees() {
  return <ProfilesPanel />;
}
