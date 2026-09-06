import { Workspace } from "@/features/dashboard";

export default function Page({ params }: { params: { slug: string } }) {
  return <Workspace page={params.slug} />;
}
