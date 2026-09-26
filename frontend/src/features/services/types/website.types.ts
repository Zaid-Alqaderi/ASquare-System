export type WebsiteStatus = "Live" | "In development";

export interface Website {
  id: string;
  name: string;
  domain: string;
  status: WebsiteStatus;
  environment: string;
  owner: string;
  lastDeploy: string;
}
