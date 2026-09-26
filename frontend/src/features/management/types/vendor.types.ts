export type VendorStatus = "Active" | "Inactive";

export interface Vendor {
  id: string;
  name: string;
  category: string;
  contact: string;
  phone: string;
  location: string;
  status: VendorStatus;
}
