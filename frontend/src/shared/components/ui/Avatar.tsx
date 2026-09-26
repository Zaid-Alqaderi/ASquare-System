const SIZES = {
  sm: "h-8 w-8 text-[11px]",
  md: "h-10 w-10 text-xs",
} as const;

export function Avatar({
  name,
  initials,
  size = "sm",
}: {
  name: string;
  initials?: string;
  size?: keyof typeof SIZES;
}) {
  return (
    <div
      title={name}
      className={`flex shrink-0 items-center justify-center rounded-full bg-asquare-tertiary font-bold text-on-tertiary ${SIZES[size]}`}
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
