export const REPOSITORY_CONTENT = {
  eyebrow: "Company files",
  title: "Files Repository",
  sub: "Every document, spreadsheet and image shared across the company and its projects, malware-scanned on upload.",
  upload: "Upload file",
  stats: {
    total: "All files",
    mine: "My uploads",
    attention: "Needs attention",
    archived: "Archived",
  },
  visibility: {
    label: "Visibility",
    help: "Who can see this. Set once at upload - it cannot be changed afterwards.",
    channelLabel: {
      General: "Company-wide",
      Department: "Department",
      AdministrationOnly: "Administration Only",
    },
    channelHint: {
      General: "Visible to every active employee.",
      Department: "Visible to the selected department, its Head, Administration and the CEO.",
      AdministrationOnly: "Visible only to Administration and the CEO.",
    },
    departmentLabel: "Department",
    departmentPlaceholder: "Select a department",
  },
  linkKind: {
    label: "Link type",
    options: {
      Drive: "Drive / folder",
      Video: "External video",
      Reel: "Reel",
      Other: "Link",
    },
  },
  empty: {
    all: {
      title: "No files yet",
      body: "Upload the first file to start the company library.",
    },
    mine: {
      title: "You have not uploaded anything",
      body: "Files you upload show up here.",
    },
    general: {
      title: "No general files",
      body: "Files that do not belong to a project show up here.",
    },
    project: {
      title: "No files in this project",
      body: "Files are attached to projects from the project page.",
    },
    type: {
      title: "No files of this type",
      body: "Try another folder or upload a file of this type.",
    },
    attention: {
      title: "Everything is clean",
      body: "No file is waiting on or failed its malware scan.",
    },
    archived: {
      title: "Nothing archived",
      body: "Archived files are hidden from the other folders and listed here.",
    },
    search: {
      title: "No files match your search",
      body: "Try a different word or clear the search.",
    },
    channel: {
      title: "Nothing here yet",
      body: "Files and links shared to this channel show up here.",
    },
  },
  links: {
    title: "External links",
    sub: "Point to a Drive folder, an external video or a Reel - for anything too large, or not meant, to upload here.",
    add: "Add link",
    empty: {
      title: "No external links yet",
      body: "Add a named link to a Google Drive, Dropbox or other external folder.",
    },
    archivedEmpty: "No archived links.",
  },
} as const;
