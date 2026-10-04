import { PASSWORD_REQUIREMENTS } from "@/features/auth/data/password-requirements.data";

export function PasswordRequirements() {
  return (
    <ul
      className="-mt-2 list-disc space-y-[0.2rem] pl-[1.15rem] text-sm text-muted"
      aria-label="Password requirements"
    >
      {PASSWORD_REQUIREMENTS.map((requirement) => (
        <li key={requirement}>{requirement}</li>
      ))}
    </ul>
  );
}
