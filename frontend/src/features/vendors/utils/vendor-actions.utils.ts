import type {
  VendorContactInput,
  VendorCreateInput,
  VendorDepartmentCapabilities,
  VendorDetail,
  VendorLinkInput,
  VendorServiceOfferingInput,
  VendorStatus,
  VendorUpdateInput,
} from "@/shared/lib/api/types/vendors.types";

type Tone = "slate" | "teal" | "amber" | "red" | "violet" | "green";

export const statusTone: Record<VendorStatus, Tone> = {
  Active: "green",
  Inactive: "slate",
};

export type VendorActions = {
  open: boolean;
  create: boolean;
  edit: boolean;
  archive: boolean;
  restore: boolean;
};

/** Which controls to show. The backend re-checks every one; this only avoids offering what would be refused. */
export function vendorActions(
  capabilities: VendorDepartmentCapabilities | null,
  vendor: { isArchived: boolean } | null = null,
): VendorActions {
  const manage = capabilities?.canManage ?? false;
  return {
    open: capabilities?.canOpen ?? false,
    create: manage,
    edit: manage && vendor !== null && !vendor.isArchived,
    archive: manage && vendor !== null && !vendor.isArchived,
    restore: manage && vendor !== null && vendor.isArchived,
  };
}

export type ContactForm = {
  id: string | null;
  fullName: string;
  jobTitle: string;
  email: string;
  phoneNumber: string;
  isPrimary: boolean;
};

export type OfferingForm = {
  id: string | null;
  serviceName: string;
  description: string;
};

export type LinkForm = { id: string | null; linkType: string; url: string };

export type VendorForm = {
  displayName: string;
  category: string;
  description: string;
  address: string;
  internalNotes: string;
  status: VendorStatus;
  contacts: ContactForm[];
  serviceOfferings: OfferingForm[];
  links: LinkForm[];
};

export const emptyContact = (): ContactForm => ({
  id: null,
  fullName: "",
  jobTitle: "",
  email: "",
  phoneNumber: "",
  isPrimary: false,
});

export const emptyOffering = (): OfferingForm => ({
  id: null,
  serviceName: "",
  description: "",
});

export const emptyLink = (): LinkForm => ({ id: null, linkType: "", url: "" });

export function toVendorForm(vendor: VendorDetail | null): VendorForm {
  if (!vendor) {
    return {
      displayName: "",
      category: "",
      description: "",
      address: "",
      internalNotes: "",
      status: "Active",
      contacts: [],
      serviceOfferings: [],
      links: [],
    };
  }
  return {
    displayName: vendor.displayName,
    category: vendor.category,
    description: vendor.description ?? "",
    address: vendor.address ?? "",
    internalNotes: vendor.internalNotes ?? "",
    status: vendor.status,
    contacts: vendor.contacts.map((contact) => ({
      id: contact.id,
      fullName: contact.fullName,
      jobTitle: contact.jobTitle ?? "",
      email: contact.email ?? "",
      phoneNumber: contact.phoneNumber ?? "",
      isPrimary: contact.isPrimary,
    })),
    serviceOfferings: vendor.serviceOfferings.map((offering) => ({
      id: offering.id,
      serviceName: offering.serviceName,
      description: offering.description ?? "",
    })),
    links: vendor.links.map((link) => ({
      id: link.id,
      linkType: link.linkType,
      url: link.url,
    })),
  };
}

/** First problem the backend would reject, so the user sees it before submitting. */
export function validateVendorForm(form: VendorForm): string | null {
  if (!form.displayName.trim()) return "Name is required.";
  if (!form.category.trim()) return "Category is required.";
  if (form.contacts.filter((contact) => contact.isPrimary).length > 1)
    return "Only one contact can be primary.";
  if (form.contacts.some((contact) => !contact.fullName.trim()))
    return "Every contact needs a name.";
  if (form.serviceOfferings.some((offering) => !offering.serviceName.trim()))
    return "Every service needs a name.";
  if (form.links.some((link) => !link.linkType.trim()))
    return "Every link needs a type.";
  if (form.links.some((link) => !isHttpsUrl(link.url.trim())))
    return "Links must be full https:// addresses.";
  return null;
}

function isHttpsUrl(value: string) {
  try {
    const url = new URL(value);
    return url.protocol === "https:" && url.hostname.length > 0;
  } catch {
    return false;
  }
}

const orNull = (value: string) => (value.trim() ? value.trim() : null);

/** New children must not carry an `id` key at all (the backend rejects one on create). */
function withId<T extends object>(
  id: string | null,
  includeIds: boolean,
  body: T,
): T & { id?: string } {
  return includeIds && id ? { id, ...body } : body;
}

function children(form: VendorForm, includeIds: boolean) {
  const contacts: VendorContactInput[] = form.contacts.map((contact) =>
    withId(contact.id, includeIds, {
      fullName: contact.fullName.trim(),
      jobTitle: orNull(contact.jobTitle),
      email: orNull(contact.email),
      phoneNumber: orNull(contact.phoneNumber),
      isPrimary: contact.isPrimary,
    }),
  );
  const serviceOfferings: VendorServiceOfferingInput[] =
    form.serviceOfferings.map((offering) =>
      withId(offering.id, includeIds, {
        serviceName: offering.serviceName.trim(),
        description: orNull(offering.description),
      }),
    );
  const links: VendorLinkInput[] = form.links.map((link) =>
    withId(link.id, includeIds, {
      linkType: link.linkType.trim(),
      url: link.url.trim(),
    }),
  );
  return { contacts, serviceOfferings, links };
}

function header(form: VendorForm) {
  return {
    displayName: form.displayName.trim(),
    category: form.category.trim(),
    description: orNull(form.description),
    address: orNull(form.address),
    internalNotes: orNull(form.internalNotes),
    status: form.status,
  };
}

export function toCreateInput(
  form: VendorForm,
  departmentId: string,
): VendorCreateInput {
  return { departmentId, ...header(form), ...children(form, false) };
}

export function toUpdateInput(
  form: VendorForm,
  rowVersion: string,
): VendorUpdateInput {
  return { rowVersion, ...header(form), ...children(form, true) };
}
