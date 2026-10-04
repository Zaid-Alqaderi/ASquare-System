import type { Metadata } from "next";

export const SITE_METADATA: Metadata = {
  title: {
    default: "A Square MFA",
    template: "%s · A Square MFA",
  },
  description:
    "Multi-factor authentication for the A Square Zero Trust environment.",
};

export const HOME_METADATA: Metadata = {
  title: "Continue",
};

export const CHALLENGE_METADATA: Metadata = {
  title: "Verify identity",
};

export const ENROLL_METADATA: Metadata = {
  title: "Set up authenticator",
};
