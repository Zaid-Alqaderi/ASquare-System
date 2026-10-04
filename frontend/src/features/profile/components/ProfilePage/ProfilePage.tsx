"use client";

import {
  employeeDisplayName,
  useCurrentEmployee,
} from "@/shared/hooks/useCurrentEmployee";
import { PROFILE_CONTENT } from "../../content";
import { useProfileSummary } from "../../hooks";
import { ProfileActivity } from "../ProfileActivity";
import { ProfileHeader } from "../ProfileHeader";
import { ProfileOverview } from "../ProfileOverview";
import { ProfileSettings } from "../ProfileSettings";
import { ProfileTabs } from "../ProfileTabs";

export default function ProfilePage() {
  const employee = useCurrentEmployee();
  const { summary, loading } = useProfileSummary(true);
  const name = employeeDisplayName(employee) ?? PROFILE_CONTENT.fallbackName;
  const { tabs } = PROFILE_CONTENT;

  return (
    <div className="space-y-6">
      <ProfileHeader name={name} summary={summary} loading={loading} />
      <ProfileTabs
        tabs={[
          {
            id: "overview",
            label: tabs.overview,
            panel: <ProfileOverview summary={summary} loading={loading} />,
          },
          { id: "activity", label: tabs.activity, panel: <ProfileActivity /> },
          {
            id: "settings",
            label: tabs.settings,
            panel: <ProfileSettings name={name} />,
          },
        ]}
      />
    </div>
  );
}
