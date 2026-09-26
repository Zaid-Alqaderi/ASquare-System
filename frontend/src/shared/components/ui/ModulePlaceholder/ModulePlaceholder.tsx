import { Panel } from "../Panel";
import { PageIcon } from "../PageIcon";
import { PageTitle } from "../PageTitle";

interface ModulePlaceholderProps {
  page: string;
  title: string;
  sub: string;
  heading: string;
  description: string;
}

/** Empty-state panel for a module whose workflows are not built yet. */
export default function ModulePlaceholder({
  page,
  title,
  sub,
  heading,
  description,
}: ModulePlaceholderProps) {
  return (
    <Panel title={<PageTitle page={page}>{title}</PageTitle>} sub={sub}>
      <div className="p-8 text-center">
        <div className="mx-auto grid h-12 w-12 place-items-center rounded-xl bg-asquare-muted">
          <PageIcon page={page} className="text-2xl" />
        </div>
        <h3 className="mt-4 font-semibold">{heading}</h3>
        <p className="mx-auto mt-2 max-w-md text-sm leading-6 text-muted">
          {description}
        </p>
      </div>
    </Panel>
  );
}
