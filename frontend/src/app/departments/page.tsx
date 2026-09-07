import { redirect } from "next/navigation";
import { SECTION_HREFS } from "@/shared/config";

export default function Page() {
  redirect(SECTION_HREFS.departments);
}
