import type { Vendor } from "@/features/management/types";
import { VendorCard } from "./VendorCard";

interface VendorsGridProps {
  vendors: Vendor[];
}

export default function VendorsGrid({ vendors }: VendorsGridProps) {
  return (
    <div className="grid gap-4 p-5 md:grid-cols-2 xl:grid-cols-3">
      {vendors.map((vendor) => (
        <VendorCard key={vendor.id} vendor={vendor} />
      ))}
    </div>
  );
}
