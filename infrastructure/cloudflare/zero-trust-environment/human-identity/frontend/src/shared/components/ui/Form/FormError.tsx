interface FormErrorProps {
  message?: string;
}

export function FormError({ message }: FormErrorProps) {
  if (!message) {
    return null;
  }

  return (
    <div
      className="rounded-lg border border-asquare-destructive/40 bg-asquare-destructive/10 px-4 py-3 text-[0.925rem] text-asquare-destructive"
      role="alert"
      aria-live="assertive"
    >
      {message}
    </div>
  );
}
