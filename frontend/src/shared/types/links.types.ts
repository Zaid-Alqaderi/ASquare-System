export interface SocialLink {
  id: string;
  label: string;
  href: string;
  icon: React.ElementType;
}

export interface SimpleLink {
  name: string;
  href: string;
  external?: boolean;
}

export interface ContactLink {
  id: string;
  label: string;
  href: string;
  icon: React.ElementType;
}
