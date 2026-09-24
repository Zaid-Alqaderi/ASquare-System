import { MdKeyboardArrowDown } from "react-icons/md";
import { UserAvatar } from "@/shared/components/ui";
import { getInitials } from "@/shared/helpers/image.helpers";
import { useCurrentEmployee } from "@/shared/providers";

export function AccountMenu() {
  const employee = useCurrentEmployee();
  const name = `${employee.firstName} ${employee.lastName}`.trim();
  const initials = getInitials(name);

  return (
    <>
      <button
        type="button"
        className="hidden cursor-pointer items-center gap-2 rounded-xl border border-transparent py-1 pl-1 pr-2 transition-colors duration-200 hover:border-asquare-border hover:bg-asquare-muted focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring sm:flex"
        aria-label={`Account menu for ${name}`}
      >
        <UserAvatar name={name} initials={initials} />
        <span className="hidden min-w-0 text-left lg:block">
          <span className="block truncate text-xs font-semibold text-primary">
            {name}
          </span>
          <span className="block truncate text-[10px] text-muted">
            {employee.email}
          </span>
        </span>
        <MdKeyboardArrowDown
          className="hidden size-4 text-subtle lg:block"
          aria-hidden
        />
      </button>

      <UserAvatar
        name={name}
        initials={initials}
        className="sm:hidden"
      />
    </>
  );
}
