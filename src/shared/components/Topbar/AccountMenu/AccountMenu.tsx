import { MdKeyboardArrowDown } from "react-icons/md";
import { UserAvatar } from "@/features/profiles/components";
import { roleLabel } from "@/shared/config";

export function AccountMenu() {
  return (
    <>
      <button
        type="button"
        className="hidden cursor-pointer items-center gap-2 rounded-xl border border-transparent py-1 pl-1 pr-2 transition-colors duration-200 hover:border-asquare-border hover:bg-asquare-muted focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring sm:flex"
        aria-label="Account menu for Salsaabiel Derbas"
      >
        <UserAvatar name="Salsaabiel Derbas" initials="SD" />
        <span className="hidden min-w-0 text-left lg:block">
          <span className="block truncate text-xs font-semibold text-primary">
            Salsaabiel Derbas
          </span>
          <span className="block truncate text-[10px] text-muted">
            {roleLabel.ADMIN}
          </span>
        </span>
        <MdKeyboardArrowDown
          className="hidden size-4 text-subtle lg:block"
          aria-hidden
        />
      </button>

      <UserAvatar
        name="Salsaabiel Derbas"
        initials="SD"
        className="sm:hidden"
      />
    </>
  );
}
