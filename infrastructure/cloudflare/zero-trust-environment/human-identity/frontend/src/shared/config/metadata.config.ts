import type { Metadata } from "next";

export const SITE_METADATA: Metadata = {
  title: {
    default: "A Square Human Identity",
    template: "%s · A Square Human Identity",
  },
  description:
    "Human credential authentication for the A Square Zero Trust environment.",
};

export const LOGIN_METADATA: Metadata = {
  title: "Sign in",
};

export const FORGOT_PASSWORD_METADATA: Metadata = {
  title: "Forgot password",
};

export const RESET_PASSWORD_METADATA: Metadata = {
  title: "Reset password",
};

export const ACTIVATE_METADATA: Metadata = {
  title: "Activate account",
};
