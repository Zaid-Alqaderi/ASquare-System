import { Login } from "@/features/auth/components";
import { LOGIN_METADATA } from "@/shared/config";

export const metadata = LOGIN_METADATA;

export default function LoginPage() {
  return <Login />;
}
