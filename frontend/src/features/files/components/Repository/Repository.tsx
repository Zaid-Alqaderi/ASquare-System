import { ModulePlaceholder } from "@/shared/components/ui";
import { REPOSITORY_CONTENT } from "@/features/files/content";

export default function Repository() {
  return <ModulePlaceholder page="files" {...REPOSITORY_CONTENT} />;
}
