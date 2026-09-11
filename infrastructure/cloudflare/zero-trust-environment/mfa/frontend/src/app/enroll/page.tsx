import { redirect } from "next/navigation";
import { ENROLLMENT_ROUTE } from "@/features/mfa/config";

export default function EnrollPage() {
  redirect(ENROLLMENT_ROUTE);
}
