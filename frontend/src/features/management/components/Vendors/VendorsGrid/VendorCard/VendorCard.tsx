import { Badge } from "@/shared/components/ui";
import type { Vendor } from "@/features/management/types";

interface VendorCardProps {
  vendor: Vendor;
}

export default function VendorCard({ vendor }: VendorCardProps) {
  return (
    <div className="rounded-lg border border-asquare-border p-4">
      <div className="flex justify-between">
        <p className="font-semibold">{vendor.name}</p>
        <Badge tone="teal">{vendor.status}</Badge>
      </div>
      <p className="mt-2 text-xs text-asquare-primary">{vendor.category}</p>
      <div className="mt-4 space-y-1 text-xs text-muted">
        <p>{vendor.contact}</p>
        <p>{vendor.phone}</p>
        <p>{vendor.location}</p>
      </div>
    </div>
  );
}
