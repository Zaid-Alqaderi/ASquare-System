import { PublicProfilePage } from "@/features/public-profile";

export default async function UserProfile({
  params,
}: {
  params: Promise<{ username: string }>;
}) {
  const { username } = await params;
  return <PublicProfilePage username={username} />;
}
