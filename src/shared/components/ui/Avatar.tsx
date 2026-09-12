export function Avatar({
  name,
  initials,
  className = "",
}: {
  name: string;
  initials?: string;
  className?: string;
}) {
  return (
    <div
      title={name}
      className={`flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-asquare-tertiary text-[11px] font-bold text-on-tertiary ${className}`}
    >
      {initials ||
        name
          .split(" ")
          .map((x) => x[0])
          .join("")
          .slice(0, 2)}
    </div>
  );
}
