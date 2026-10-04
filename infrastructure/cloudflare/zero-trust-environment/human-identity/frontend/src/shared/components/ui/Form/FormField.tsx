import clsx from "clsx";
import { forwardRef, type InputHTMLAttributes, type ReactNode } from "react";

interface FormFieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  error?: string;
  hint?: ReactNode;
}

export const FormField = forwardRef<HTMLInputElement, FormFieldProps>(
  function FormField(
    { id, label, error, hint, className, ...inputProps },
    ref,
  ) {
    const fieldId = id ?? inputProps.name;
    const errorId = fieldId ? `${fieldId}-error` : undefined;
    const hintId = fieldId ? `${fieldId}-hint` : undefined;

    return (
      <div className="grid gap-2">
        <label
          className="text-[0.925rem] font-semibold text-primary"
          htmlFor={fieldId}
        >
          {label}
        </label>
        <input
          id={fieldId}
          ref={ref}
          className={clsx(
            "w-full min-h-11 rounded-lg border bg-asquare-panel px-3.5 py-2.5 text-primary outline-none transition-colors duration-200",
            "border-asquare-border-strong hover:enabled:border-asquare-accent",
            "focus:border-asquare-ring focus:ring-2 focus:ring-asquare-ring/40",
            "disabled:cursor-not-allowed disabled:bg-asquare-muted disabled:opacity-70",
            error && "border-asquare-destructive",
            className,
          )}
          aria-invalid={!!error}
          aria-describedby={[
            error && errorId,
            hint && hintId,
          ]
            .filter(Boolean)
            .join(" ") || undefined}
          {...inputProps}
        />
        {hint && (
          <div id={hintId} className="m-0 text-sm text-muted">
            {hint}
          </div>
        )}
        {error && (
          <p
            id={errorId}
            className="m-0 text-sm text-asquare-destructive"
            role="alert"
          >
            {error}
          </p>
        )}
      </div>
    );
  },
);
