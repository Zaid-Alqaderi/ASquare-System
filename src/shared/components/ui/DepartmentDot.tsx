export function DepartmentDot({ id }: { id: string }) {
  const colors: { [key: string]: string } = {
    marketing: "bg-violet-500",
    it: "bg-brand-500",
    events: "bg-orange-500",
  };
  return (
    <span
      className={
        "mr-2 inline-block h-2 w-2 rounded-full " +
        (colors[id] || "bg-slate-400")
      }
    />
  );
}
