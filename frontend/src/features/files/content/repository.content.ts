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
  },
  links: {
    title: "External links",
    sub: "Point to content hosted on an external drive (Google Drive, Dropbox, etc.) for anything too large to upload here.",
    add: "Add link",
    empty: {
      title: "No external links yet",
      body: "Add a named link to a Google Drive, Dropbox or other external folder.",
    },
    archivedEmpty: "No archived links.",
  },
} as const;
