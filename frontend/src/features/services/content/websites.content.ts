export const WEBSITES_CONTENT = {
  title: "Main Website",
  sub: "Controls for the public A Square website. Page content itself is edited live in the CMS editor.",
  loading: "Loading the Main Website settings…",
  loadFailed: "The Main Website settings could not be loaded.",
  retry: "Try again",

  cmsOpen: "Open CMS",
  cmsOpening: "Opening…",
  cmsFailed: "The CMS could not be opened.",
  cmsNotConfigured:
    "CMS access is not set up on the server yet (Website:Cms:Origin).",
  cmsPopupBlocked: "Your browser blocked the new tab. Allow pop-ups and try again.",

  statusLive: "Live",
  statusMaintenance: "Maintenance mode",

  connection: {
    title: "Public site connection",
    sub: "The machine identity the public site's API uses to talk to this system. Only its status is shown: secrets are stored hashed and can never be read back.",
    clientId: "Client ID",
    status: "Status",
    credentials: "Active credentials",
    lastRotated: "Last rotated",
    never: "Never: no credential has been issued yet",
    rotate: "Rotate credential",
    rotating: "Rotating…",
    revokePrevious: "Revoke previous credentials",
    revoking: "Revoking…",
    rotateConfirmTitle: "Issue a new credential?",
    rotateConfirmBody:
      "A new secret is generated and shown once. The current credential keeps working until you revoke it, so the public site is not cut off while you switch it over.",
    rotateConfirm: "Issue new credential",
    cancel: "Cancel",
    secretTitle: "Copy the new secret now",
    secretWarning:
      "This is the only time the secret is shown. It is not stored anywhere readable and cannot be shown again.",
    secretSteps: [
      "Set MACHINE_CLIENT_SECRET on the public site's API service to this value.",
      "Restart that service (the website itself does not need a redeploy).",
      "Come back and revoke the previous credentials.",
    ],
    copy: "Copy",
    copied: "Copied",
    secretDone: "I have copied it",
    revokeHint:
      "Older credentials are still active. Revoke them once the public site runs on the newest one.",
  },

  metadata: {
    title: "Metadata",
    sub: "What search engines and link previews show for the site.",
    description: "Meta description",
    descriptionHint:
      "Shown in search results and link previews. Keep it under about 160 characters.",
    cmsLink: "CMS editor link",
    cmsLinkHint:
      "The address of the website deployment that runs with the CMS editor switched on (the editor is not a separate page).",
  },

  toggles: {
    title: "Availability & visibility",
    sub: "Changes apply as soon as you save. No restart is needed.",
    serviceRequests: "Service requests",
    serviceRequestsHint:
      "Visitors can send a service request from the Start a project pages.",
    meetings: "Meeting requests",
    meetingsHint: "Visitors can book a meeting from the Contact page.",
    careers: "Career applications",
    careersHint: "Visitors can apply to open roles.",
    maintenance: "Maintenance mode",
    maintenanceHint:
      "Replaces the whole public site with a maintenance page and asks search engines not to index it.",
    maintenanceWarning:
      "The public website will be offline for every visitor once you save.",
    robots: "Search engine indexing",
    robotsHint:
      "Off asks search engines not to index the site (robots.txt disallow and noindex). Use it for staging.",
  },

  availability: {
    title: "Availability schedule",
    sub: "One weekly schedule shared by meetings, service requests and career applications. Meetings can only be booked inside it, and service requests and career applications are only accepted while it is open.",
    timeZone: "Time zone",
    timeZoneHint: "The schedule is read in this zone, for example Asia/Amman.",
    horizon: "Bookable days ahead",
    horizonHint:
      "How far ahead the public calendar reaches, today included. 7 offers the coming week; each day shows only the times opened below for its weekday.",
    open: "Open",
    closed: "Closed",
    gridLabel: "Weekly availability calendar",
    gridHelp:
      "Drag over empty time to open it, or over open time to close it. With the keyboard: arrow keys move, Space toggles half an hour.",
    showAllHours: "Show all 24 hours",
    presetWeekdays: "Mon–Fri, 09:00–17:00",
    presetEveryDay: "Every day, 09:00–17:00",
    clearAll: "Clear all",
  },

  branding: {
    title: "Branding & social",
    sub: "Images must be served from the public site itself (a path starting with /) to load under its security policy.",
    logo: "Logo",
    favicon: "Favicon",
    social: "Social links",
    platform: "Platform",
    url: "Link",
    addLink: "Add link",
    remove: "Remove",
    none: "No social links yet.",
  },

  analytics: {
    title: "Analytics",
    sub: "Stored for the public site's analytics integration.",
    id: "Analytics ID",
    idHint:
      "For example a Google Analytics measurement ID such as G-XXXXXXXXXX. Leave empty for none.",
  },

  save: "Save changes",
  saving: "Saving…",
  discard: "Discard changes",
  unsaved: "You have unsaved changes",
  saved: "Saved. The public site picks the change up within a few seconds.",
  conflict:
    "Someone else saved changes first. The latest settings have been loaded; review them and save again.",
  problems: "Fix these before saving:",
} as const;
