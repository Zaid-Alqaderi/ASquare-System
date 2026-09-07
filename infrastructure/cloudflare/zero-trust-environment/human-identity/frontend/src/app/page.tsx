import { redirect } from "next/navigation";
import { LOGIN_ROUTE } from "@/features/auth/config";

export default function HomePage() {
  redirect(LOGIN_ROUTE);
}
