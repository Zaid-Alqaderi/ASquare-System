import type { ReactNode } from "react";

interface FormSuccessProps {
  title: string;
  message: string;
  children?: ReactNode;
}

export function FormSuccess({ title, message, children }: FormSuccessProps) {
  return (
    <div className="grid gap-4" role="status" aria-live="polite">
      <h2 className="m-0 font-heading text-xl text-asquare-success">{title}</h2>
      <p className="m-0 rounded-lg border border-asquare-success/40 bg-asquare-success/10 px-4 py-3 text-primary">
        {message}
      </p>
      {children}
    </div>
  );
}
