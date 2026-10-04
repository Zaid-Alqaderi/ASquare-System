import { ServicesAccessGate, Websites } from "@/features/services";

export default function Page() {
  return (
    <ServicesAccessGate kind="websites">
      <Websites />
    </ServicesAccessGate>
  );
}
