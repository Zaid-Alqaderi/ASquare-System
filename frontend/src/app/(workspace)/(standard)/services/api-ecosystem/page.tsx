import { ServicesAccessGate } from "@/features/services";
import { SecretManagementPage } from "@/features/secret-management/components/SecretManagementPage";

export default function Page() {
  return (
    <ServicesAccessGate kind="api-ecosystem">
      <SecretManagementPage />
    </ServicesAccessGate>
  );
}
