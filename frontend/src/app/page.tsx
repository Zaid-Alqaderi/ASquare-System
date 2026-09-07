import { redirect } from "next/navigation";
import { PAGE_HREFS } from "@/shared/config";

export default function Home() {
  redirect(PAGE_HREFS.dashboard);
}
