import { ModulePlaceholder } from "@/shared/components/ui";
import { REPOSITORY_CONTENT } from "./Repository.content";

export default function Repository() {
  return <ModulePlaceholder page="files" {...REPOSITORY_CONTENT} />;
}
