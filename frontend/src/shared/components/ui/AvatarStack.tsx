import type { ProfileGender } from "@/shared/lib/api";
import { Avatar } from "./Avatar";
import { ProfileAvatarLink } from "./ProfileAvatarLink";

export interface AvatarStackPerson {
  employeeId: string;
  name: string;
  gender?: ProfileGender | null;
}

/** Overlapping avatars with a "+N" overflow chip once `max` is exceeded. No equivalent existed; composed from `Avatar`. */
export function AvatarStack({
  people,
  max = 5,
}: {
  people: AvatarStackPerson[];
  max?: number;
}) {
  const visible = people.slice(0, max);
  const extra = people.length - visible.length;

  if (people.length === 0) {
    return <span className="text-xs text-muted">No members</span>;
  }

  return (
    <div className="flex -space-x-2">
      {visible.map((person) => (
        <ProfileAvatarLink
          key={person.employeeId}
          employeeId={person.employeeId}
          className="rounded-full ring-2 ring-[var(--asquare-panel)]"
        >
          <Avatar name={person.name} employeeId={person.employeeId} gender={person.gender} />
        </ProfileAvatarLink>
      ))}
      {extra > 0 && (
        <span
          title={`${extra} more`}
          className="flex h-8 w-8 items-center justify-center rounded-full bg-asquare-muted text-[11px] font-bold text-muted ring-2 ring-[var(--asquare-panel)]"
        >
          +{extra}
        </span>
      )}
    </div>
  );
}
