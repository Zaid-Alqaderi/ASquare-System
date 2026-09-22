import { TASKS_CONTENT } from "@/features/work/content";
import { TASKS } from "@/features/work/data";
import { TaskTable } from "./TaskTable";

export default function Tasks() {
  return (
    <TaskTable
      rows={TASKS}
      title={TASKS_CONTENT.title}
      sub={TASKS_CONTENT.sub}
    />
  );
}
