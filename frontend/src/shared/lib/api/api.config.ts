export const DEFAULT_LOCAL_INTERNAL_API_BASE_URL = "http://localhost:8080";

export const API_PATHS = {
  session: {
    establish: "/api/v1/session/establish",
    refresh: "/api/v1/session/refresh",
    logout: "/api/v1/session/logout",
    me: "/api/v1/me",
  },
  organization: {
    myPermissions: "/api/v1/organization/me/permissions",
  },
  careers: {
    publicList: "/api/v1/career-opportunities",
    management: "/api/v1/careers/opportunities",
    capabilities: "/api/v1/careers/opportunities/capabilities",
    byId: (opportunityId: string) =>
      `/api/v1/careers/opportunities/${encodeURIComponent(opportunityId)}`,
    archive: (opportunityId: string) =>
      `/api/v1/careers/opportunities/${encodeURIComponent(opportunityId)}/archive`,
  },
  profiles: {
    list: "/api/v1/profiles",
    me: "/api/v1/profiles/me",
    meAvatar: "/api/v1/profiles/me/avatar",
    meActivity: "/api/v1/profiles/me/activity",
    byId: (employeeId: string) =>
      `/api/v1/profiles/${encodeURIComponent(employeeId)}`,
    byUsername: (username: string) =>
      `/api/v1/profiles/by-username/${encodeURIComponent(username)}`,
    avatarById: (employeeId: string) =>
      `/api/v1/profiles/${encodeURIComponent(employeeId)}/avatar`,
  },
  calendar: {
    list: "/api/v1/calendar",
    create: "/api/v1/calendar",
    byId: (id: string) => `/api/v1/calendar/${encodeURIComponent(id)}`,
    cancel: (id: string) => `/api/v1/calendar/${encodeURIComponent(id)}/cancel`,
    archive: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/archive`,
    restore: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/restore`,
    participants: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/participants`,
    details: (calendarEntryId: string) =>
      `/api/v1/calendar/${encodeURIComponent(calendarEntryId)}/details`,
    detailsNotes: (calendarEntryId: string) =>
      `/api/v1/calendar/${encodeURIComponent(calendarEntryId)}/details/notes`,
    detailsDiscussionPoints: (calendarEntryId: string) =>
      `/api/v1/calendar/${encodeURIComponent(calendarEntryId)}/details/discussion-points`,
    detailsDecisions: (calendarEntryId: string) =>
      `/api/v1/calendar/${encodeURIComponent(calendarEntryId)}/details/decisions`,
    detailsActionItems: (calendarEntryId: string) =>
      `/api/v1/calendar/${encodeURIComponent(calendarEntryId)}/details/action-items`,
  },
  leave: {
    list: "/api/v1/leave",
    availability: "/api/v1/leave/availability",
    byId: (leaveRequestId: string) =>
      `/api/v1/leave/${encodeURIComponent(leaveRequestId)}`,
    decide: (leaveRequestId: string) =>
      `/api/v1/leave/${encodeURIComponent(leaveRequestId)}/decide`,
    resubmit: (leaveRequestId: string) =>
      `/api/v1/leave/${encodeURIComponent(leaveRequestId)}/resubmit`,
    cancel: (leaveRequestId: string) =>
      `/api/v1/leave/${encodeURIComponent(leaveRequestId)}/cancel`,
  },
  vendors: {
    list: "/api/v1/vendors",
    capabilities: "/api/v1/vendors/capabilities",
    byId: (vendorId: string) =>
      `/api/v1/vendors/${encodeURIComponent(vendorId)}`,
    archive: (vendorId: string) =>
      `/api/v1/vendors/${encodeURIComponent(vendorId)}/archive`,
    restore: (vendorId: string) =>
      `/api/v1/vendors/${encodeURIComponent(vendorId)}/restore`,
  },
  tasks: {
    list: "/api/v1/tasks",
    create: "/api/v1/tasks",
    byId: (taskId: string) => `/api/v1/tasks/${encodeURIComponent(taskId)}`,
    cancel: (taskId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/cancel`,
    archive: (taskId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/archive`,
    restore: (taskId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/restore`,
    acceptAssignment: (taskId: string, assignmentId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/assignments/${encodeURIComponent(assignmentId)}/accept`,
    rejectAssignment: (taskId: string, assignmentId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/assignments/${encodeURIComponent(assignmentId)}/reject`,
    startAssignment: (taskId: string, assignmentId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/assignments/${encodeURIComponent(assignmentId)}/start`,
    completeAssignment: (taskId: string, assignmentId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/assignments/${encodeURIComponent(assignmentId)}/complete`,
    withdrawAssignment: (taskId: string, assignmentId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/assignments/${encodeURIComponent(assignmentId)}/withdraw`,
    replaceAssignment: (taskId: string, assignmentId: string) =>
      `/api/v1/tasks/${encodeURIComponent(taskId)}/assignments/${encodeURIComponent(assignmentId)}/replace`,
  },
  files: {
    list: "/api/v1/files",
    upload: "/api/v1/files",
    byId: (repositoryFileId: string) =>
      `/api/v1/files/${encodeURIComponent(repositoryFileId)}`,
    versions: (repositoryFileId: string) =>
      `/api/v1/files/${encodeURIComponent(repositoryFileId)}/versions`,
    replace: (repositoryFileId: string) =>
      `/api/v1/files/${encodeURIComponent(repositoryFileId)}/replace`,
    archive: (repositoryFileId: string) =>
      `/api/v1/files/${encodeURIComponent(repositoryFileId)}/archive`,
    restore: (repositoryFileId: string) =>
      `/api/v1/files/${encodeURIComponent(repositoryFileId)}/restore`,
    download: (repositoryFileId: string) =>
      `/api/v1/files/${encodeURIComponent(repositoryFileId)}/download`,
    links: {
      list: "/api/v1/files/links",
      create: "/api/v1/files/links",
      byId: (externalLinkId: string) =>
        `/api/v1/files/links/${encodeURIComponent(externalLinkId)}`,
      archive: (externalLinkId: string) =>
        `/api/v1/files/links/${encodeURIComponent(externalLinkId)}/archive`,
      restore: (externalLinkId: string) =>
        `/api/v1/files/links/${encodeURIComponent(externalLinkId)}/restore`,
    },
  },
  reports: {
    list: "/api/v1/reports",
    capabilities: "/api/v1/reports/capabilities",
    byId: (reportId: string) => `/api/v1/reports/${encodeURIComponent(reportId)}`,
    submit: (reportId: string) => `/api/v1/reports/${encodeURIComponent(reportId)}/submit`,
    review: (reportId: string) => `/api/v1/reports/${encodeURIComponent(reportId)}/review`,
    attachments: (reportId: string) => `/api/v1/reports/${encodeURIComponent(reportId)}/attachments`,
    attachment: (reportId: string, attachmentId: string) =>
      `/api/v1/reports/${encodeURIComponent(reportId)}/attachments/${encodeURIComponent(attachmentId)}/download`,
  },
  notes: {
    list: "/api/v1/notes",
    byId: (noteId: string) => `/api/v1/notes/${encodeURIComponent(noteId)}`,
    archive: (noteId: string) => `/api/v1/notes/${encodeURIComponent(noteId)}/archive`,
    restore: (noteId: string) => `/api/v1/notes/${encodeURIComponent(noteId)}/restore`,
  },
  // Provisional: the Projects module's Application/Api layer does not exist yet (schema-only as of
  // docs/internal-system/decisions/D-040-PROJECTS-MODULE.md). These paths document the intended contract.
  projects: {
    list: "/api/v1/projects",
    byId: (projectId: string) => `/api/v1/projects/${encodeURIComponent(projectId)}`,
    overview: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/overview`,
    board: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/board`,
    moveCard: (taskId: string) =>
      `/api/v1/projects/board/cards/${encodeURIComponent(taskId)}/move`,
    addColumn: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/board/columns`,
    renameColumn: (projectId: string, columnId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/board/columns/${encodeURIComponent(columnId)}`,
    reorderColumns: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/board/columns/reorder`,
    deleteColumn: (projectId: string, columnId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/board/columns/${encodeURIComponent(columnId)}`,
    docs: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/docs`,
    files: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/files`,
    members: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/members`,
    removeMember: (projectId: string, employeeId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/members/${encodeURIComponent(employeeId)}`,
    chat: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/chat`,
    rename: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/rename`,
    cancel: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/cancel`,
    archive: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/archive`,
    restore: (projectId: string) =>
      `/api/v1/projects/${encodeURIComponent(projectId)}/restore`,
  },
  submissions: {
    serviceRequests: {
      list: "/api/v1/submissions/service-requests",
      byId: (id: string) =>
        `/api/v1/submissions/service-requests/${encodeURIComponent(id)}`,
      status: (id: string) =>
        `/api/v1/submissions/service-requests/${encodeURIComponent(id)}/status`,
      attachment: (id: string, attachmentId: string) =>
        `/api/v1/submissions/service-requests/${encodeURIComponent(id)}/attachments/${encodeURIComponent(attachmentId)}`,
    },
    careerApplications: {
      list: "/api/v1/submissions/career-applications",
      byId: (id: string) =>
        `/api/v1/submissions/career-applications/${encodeURIComponent(id)}`,
      status: (id: string) =>
        `/api/v1/submissions/career-applications/${encodeURIComponent(id)}/status`,
      cv: (id: string) =>
        `/api/v1/submissions/career-applications/${encodeURIComponent(id)}/cv`,
    },
  },
  employment: {
    employees: "/api/v1/employment/employees",
    employeeById: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}`,
    activate: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/activate`,
    resendActivation: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/activation`,
    deactivate: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/deactivate`,
    reactivate: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/reactivate`,
    promote: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/promote`,
    transfer: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/transfer`,
    revokeDepartment: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/department/revoke`,
    assignRole: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/roles`,
    revokeRole: (employeeId: string, roleCode: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/roles/${encodeURIComponent(roleCode)}/revoke`,
    assignCommittee: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/committee-memberships`,
    revokeCommittee: (employeeId: string, membershipId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/committee-memberships/${encodeURIComponent(membershipId)}/revoke`,
    addStrike: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/strikes`,
    removeStrike: (employeeId: string, strikeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/strikes/${encodeURIComponent(strikeId)}/revoke`,
    ceoHandover: "/api/v1/employment/ceo/handover",
    permissions: "/api/v1/employment/permissions",
    committees: "/api/v1/employment/committees",
    committeeById: (committeeId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}`,
    committeeDeactivate: (committeeId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}/deactivate`,
    committeeReactivate: (committeeId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}/reactivate`,
    committeePermissions: (committeeId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}/permissions`,
    committeeMembers: (committeeId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}/members`,
    committeeMemberRevoke: (committeeId: string, membershipId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}/members/${encodeURIComponent(membershipId)}/revoke`,
    committeeMemberPermissions: (committeeId: string, membershipId: string) =>
      `/api/v1/employment/committees/${encodeURIComponent(committeeId)}/members/${encodeURIComponent(membershipId)}/permissions`,
    employeePermissions: (employeeId: string) =>
      `/api/v1/employment/employees/${encodeURIComponent(employeeId)}/permissions`,
  },
  chat: {
    notificationPreference: "/api/internal/v1/chat/preferences/notifications",
    conversations: "/api/internal/v1/chat/conversations",
    archive: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/archive`,
    unarchive: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/unarchive`,
    markUnread: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/unread`,
    groupDetails: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/details`,
    groupPicture: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/picture`,
    memberNickname: (conversationId: string, employeeId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/members/${encodeURIComponent(employeeId)}/nickname`,
    mute: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/mute`,
    delivered: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/delivered`,
    mutualGroups: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/mutual-groups`,
    pinnedMessages: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/pinned-messages`,
    messagePin: (conversationId: string, messageId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/messages/${encodeURIComponent(messageId)}/pin`,
    messageHideForMe: (conversationId: string, messageId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/messages/${encodeURIComponent(messageId)}/me`,
    deleteForMe: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/me`,
    directConversations: "/api/internal/v1/chat/direct-conversations",
    groupConversations: "/api/internal/v1/chat/group-conversations",
    messages: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/messages`,
    events: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/events`,
    members: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/members`,
    memberRole: (conversationId: string, employeeId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/members/${encodeURIComponent(employeeId)}/role`,
    member: (conversationId: string, employeeId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/members/${encodeURIComponent(employeeId)}`,
    leave: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/leave`,
    ownership: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/ownership`,
    message: (conversationId: string, messageId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/messages/${encodeURIComponent(messageId)}`,
    read: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/read`,
    attachments: (conversationId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/attachments`,
    attachment: (conversationId: string, attachmentId: string) =>
      `/api/internal/v1/chat/conversations/${encodeURIComponent(conversationId)}/attachments/${encodeURIComponent(attachmentId)}`,
  },
  staff: {
    directory: "/api/internal/v1/staff",
  },
  website: {
    settings: "/api/internal/v1/website/settings",
    apiClient: "/api/internal/v1/website/api-client",
    apiClientRotate: "/api/internal/v1/website/api-client/rotate",
    apiClientRevokePrevious:
      "/api/internal/v1/website/api-client/revoke-previous",
    cmsAccess: "/api/internal/v1/website/cms-access",
  },
  secrets: {
    list: "/api/internal/v1/secrets",
    create: "/api/internal/v1/secrets",
    byId: (id: string) => `/api/internal/v1/secrets/${encodeURIComponent(id)}`,
    rotate: (id: string) =>
      `/api/internal/v1/secrets/${encodeURIComponent(id)}/rotate`,
    revoke: (id: string) =>
      `/api/internal/v1/secrets/${encodeURIComponent(id)}/revoke`,
    audit: (id: string) =>
      `/api/internal/v1/secrets/${encodeURIComponent(id)}/audit`,
  },
  departments: {
    internal: "/api/internal/v1/departments",
    internalServiceById: (id: string) =>
      `/api/internal/v1/departments/services/${encodeURIComponent(id)}`,
  },
  cms: {
    homeDraft: "/api/v1/cms/home/draft",
    home: "/api/v1/cms/home",
    homeBlock: (blockKind: string) =>
      `/api/v1/cms/home/blocks/${encodeURIComponent(blockKind)}`,
    homePublish: "/api/v1/cms/home/publish",
    companyDraft: "/api/v1/cms/company/draft",
    company: "/api/v1/cms/company",
    companyValue: (valueId: string) =>
      `/api/v1/cms/company/values/${encodeURIComponent(valueId)}`,
    companyPublish: "/api/v1/cms/company/publish",
    contactDraft: "/api/v1/cms/contact/draft",
    contactSection: (sectionKind: string) =>
      `/api/v1/cms/contact/sections/${encodeURIComponent(sectionKind)}`,
    contactPublish: "/api/v1/cms/contact/publish",
    contactChannelDraft: (channelId: string) =>
      `/api/v1/cms/contact/channels/${encodeURIComponent(channelId)}/draft`,
    contactChannel: (channelId: string) =>
      `/api/v1/cms/contact/channels/${encodeURIComponent(channelId)}`,
    contactChannelPublish: (channelId: string) =>
      `/api/v1/cms/contact/channels/${encodeURIComponent(channelId)}/publish`,
    departmentDraft: (publicRouteKey: string) =>
      `/api/v1/cms/departments/${encodeURIComponent(publicRouteKey)}/draft`,
    department: (publicRouteKey: string) =>
      `/api/v1/cms/departments/${encodeURIComponent(publicRouteKey)}`,
    departmentFeature: (publicRouteKey: string, featureId: string) =>
      `/api/v1/cms/departments/${encodeURIComponent(publicRouteKey)}/features/${encodeURIComponent(featureId)}`,
    departmentPublish: (publicRouteKey: string) =>
      `/api/v1/cms/departments/${encodeURIComponent(publicRouteKey)}/publish`,
  },
  content: {
    management: "/api/v1/content",
  },
} as const;
