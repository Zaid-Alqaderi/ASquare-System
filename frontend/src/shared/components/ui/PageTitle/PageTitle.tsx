import type { ReactNode } from "react";
import { PageIcon } from "../PageIcon";

interface PageTitleProps {
  page: string;
  children: ReactNode;
}

export default function PageTitle({ page, children }: PageTitleProps) {
  return (
    <span className="flex items-center gap-2">
      <PageIcon page={page} className="text-lg" />
      {children}
    </span>
  );
}
