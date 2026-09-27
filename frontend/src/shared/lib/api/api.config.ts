export const DEFAULT_LOCAL_INTERNAL_API_BASE_URL = "http://localhost:8080";

export const API_PATHS = {
  session: {
    establish: "/api/v1/session/establish",
    refresh: "/api/v1/session/refresh",
    logout: "/api/v1/session/logout",
    me: "/api/v1/me",
  },
  profiles: {
    list: "/api/v1/profiles",
    me: "/api/v1/profiles/me",
    byId: (employeeId: string) =>
      `/api/v1/profiles/${encodeURIComponent(employeeId)}`,
  },
  calendar: {
    list: "/api/v1/calendar",
    create: "/api/v1/calendar",
    byId: (id: string) => `/api/v1/calendar/${encodeURIComponent(id)}`,
    cancel: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/cancel`,
    archive: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/archive`,
    restore: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/restore`,
    participants: (id: string) =>
      `/api/v1/calendar/${encodeURIComponent(id)}/participants`,
    details: (calendarEntryId: string) =>
      `/api/v1/calendar/${encodeURIComponent(calendarEntryId)}/details`,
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
  },
  vendors: {
    list: "/api/v1/vendors",
    create: "/api/v1/vendors",
    byId: (vendorId: string) =>
      `/api/v1/vendors/${encodeURIComponent(vendorId)}`,
    archive: (vendorId: string) =>
      `/api/v1/vendors/${encodeURIComponent(vendorId)}/archive`,
    restore: (vendorId: string) =>
      `/api/v1/vendors/${encodeURIComponent(vendorId)}/restore`,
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
    ceoHandover: "/api/v1/employment/ceo/handover",
  },
  chat: {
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
