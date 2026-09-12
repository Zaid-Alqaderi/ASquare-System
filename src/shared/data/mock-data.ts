import { AdminAccount, ChatMessage, Meeting, Project, Task, UploadedFile, User, Vendor } from '@/shared/types';

export const users: User[] = [
  {
    id: 'u1',
    name: 'Salsaabiel Derbas',
    initials: 'SD',
    email: 'rana@asquare.co',
    role: 'ADMIN',
    department: 'marketing',
    title: 'Operations Director',
    points: 942,
    workNumber: 'WN-1001',
    bio: 'Operations Director with 8+ years of experience in brand strategy, corporate governance, and cross-functional team leadership.',
    skills: [
      { id: 's1', skillName: 'Operations Management', displayOrder: 1 },
      { id: 's2', skillName: 'Strategic Planning', displayOrder: 2 },
      { id: 's3', skillName: 'Brand Strategy', displayOrder: 3 }
    ]
  },
  {
    id: 'u2',
    name: 'Omar Khalil',
    initials: 'OK',
    email: 'omar@asquare.co',
    role: 'DEPARTMENT_MANAGER',
    department: 'it',
    title: 'IT Department Manager',
    points: 885,
    workNumber: 'WN-1002',
    bio: 'Senior Tech Lead specializing in Next.js, Cloud Infrastructure, microservices, and client portal engineering.',
    skills: [
      { id: 's4', skillName: 'System Architecture', displayOrder: 1 },
      { id: 's5', skillName: 'Fullstack Engineering', displayOrder: 2 },
      { id: 's6', skillName: 'Cybersecurity Audit', displayOrder: 3 }
    ]
  },
  {
    id: 'u3',
    name: 'Maya Nasser',
    initials: 'MN',
    email: 'maya@asquare.co',
    role: 'EMPLOYEE',
    department: 'marketing',
    title: 'Senior Content Strategist',
    points: 716,
    workNumber: 'WN-1003',
    bio: 'Creative Copywriter and Content Strategist managing Q4 multi-channel media distribution.',
    skills: [
      { id: 's7', skillName: 'Content Marketing', displayOrder: 1 },
      { id: 's8', skillName: 'SEO Optimization', displayOrder: 2 }
    ]
  },
  {
    id: 'u4',
    name: 'Tariq Saleh',
    initials: 'TS',
    email: 'tariq@asquare.co',
    role: 'EMPLOYEE',
    department: 'events',
    title: 'Event Producer',
    points: 652,
    leave: 'Annual leave until 12 Sep',
    workNumber: 'WN-1004',
    bio: 'Experienced Event Producer handling technical vendor coordination and venue production for Amman Tech Summit.',
    skills: [
      { id: 's9', skillName: 'Event Production', displayOrder: 1 },
      { id: 's10', skillName: 'Vendor Logistics', displayOrder: 2 }
    ]
  },
  {
    id: 'u5',
    name: 'Lina Ayyad',
    initials: 'LA',
    email: 'lina@asquare.co',
    role: 'FREELANCER',
    department: 'events',
    title: 'Freelance Designer',
    points: 428,
    workNumber: 'WN-1005',
    bio: 'Freelance UI/UX and Visual Identity Designer for digital media and corporate summit graphics.',
    skills: [
      { id: 's11', skillName: 'UI/UX Design', displayOrder: 1 },
      { id: 's12', skillName: 'Brand Identity', displayOrder: 2 }
    ]
  }
];

export const tasks: Task[] = [
  { id: 'TSK-1082', title: 'Approve Q4 campaign media plan', department: 'marketing', assignee: 'Maya Nasser', project: 'Q4 Brand Campaign', priority: 'High', deadline: 'Today, 4:00 PM', status: 'In Progress', viewed: true },
  { id: 'TSK-1079', title: 'Finalize venue technical checklist', department: 'events', assignee: 'Tariq Saleh', project: 'Amman Tech Summit', priority: 'High', deadline: 'Tomorrow', status: 'Delayed', viewed: true },
  { id: 'TSK-1075', title: 'Review client portal security audit', department: 'it', assignee: 'Omar Khalil', project: 'Client Portal v2', priority: 'Medium', deadline: 'Sep 05', status: 'Approved', viewed: true },
  { id: 'TSK-1071', title: 'Prepare social content calendar', department: 'marketing', assignee: 'Lina Ayyad', project: 'Q4 Brand Campaign', priority: 'Medium', deadline: 'Sep 06', status: 'Added', viewed: false },
  { id: 'TSK-1068', title: 'Confirm catering service order', department: 'events', assignee: 'Tariq Saleh', project: 'Amman Tech Summit', priority: 'Low', deadline: 'Aug 29', status: 'Done', viewed: true }
];

export const projects: Project[] = [
  { id: 'PRJ-01', name: 'Q4 Brand Campaign', department: 'marketing', manager: 'Salsaabiel Derbas', deadline: 'Oct 15, 2026', progress: 72, status: 'Active', team: 8 },
  { id: 'PRJ-02', name: 'Client Portal v2', department: 'it', manager: 'Omar Khalil', deadline: 'Nov 02, 2026', progress: 48, status: 'Active', team: 6 },
  { id: 'PRJ-03', name: 'Amman Tech Summit', department: 'events', manager: 'Tariq Saleh', deadline: 'Sep 24, 2026', progress: 84, status: 'Active', team: 12 },
  { id: 'PRJ-04', name: 'Website Accessibility Refresh', department: 'it', manager: 'Omar Khalil', deadline: 'Dec 11, 2026', progress: 18, status: 'Planning', team: 4 }
];

export const meetings: Meeting[] = [
  {
    id: 'MET-22',
    title: 'Brand campaign alignment',
    department: 'marketing',
    date: 'Today',
    time: '10:30 AM – 11:15 AM',
    type: 'Department Meeting',
    attendees: 7,
    status: 'Upcoming',
    project: 'Q4 Brand Campaign',
    calendarEntryId: 'CAL-2026-0901',
    additionalInfo: 'Main Boardroom & Google Meet',
    content: 'Reviewing Q4 brand assets, press releases, and budget allocation across digital channels.',
    displayOrder: 1,
    description: 'Executive alignment meeting for Q4 media launch.',
    ownerEmployeeId: 'u1',
    dueAt: '2026-09-15 11:15 AM',
    linkedTaskId: 'TSK-1082'
  },
  {
    id: 'MET-23',
    title: 'Client Portal design review',
    department: 'it',
    date: 'Today',
    time: '2:00 PM – 3:00 PM',
    type: 'Project Meeting',
    attendees: 5,
    status: 'Upcoming',
    project: 'Client Portal v2',
    calendarEntryId: 'CAL-2026-0902',
    additionalInfo: 'Virtual Call - Link sent via Email',
    content: 'Evaluating security audit requirements, OAuth integration, and user dashboard layouts.',
    displayOrder: 2,
    description: 'Technical Architecture & Security Review.',
    ownerEmployeeId: 'u2',
    dueAt: '2026-09-15 3:00 PM',
    linkedTaskId: 'TSK-1075'
  },
  {
    id: 'MET-24',
    title: 'Venue walkthrough',
    department: 'events',
    date: 'Sep 03',
    time: '9:00 AM – 11:00 AM',
    type: 'On-site Meeting',
    attendees: 4,
    status: 'Upcoming',
    project: 'Amman Tech Summit',
    calendarEntryId: 'CAL-2026-0903',
    additionalInfo: 'Amman Convention Center - Hall B',
    content: 'On-site walkthrough for audio-visual setup, stage lighting, and vendor booth placement.',
    displayOrder: 3,
    description: 'Amman Tech Summit technical walkthrough.',
    ownerEmployeeId: 'u4',
    dueAt: '2026-09-18 11:00 AM',
    linkedTaskId: 'TSK-1079'
  },
  {
    id: 'MET-19',
    title: 'Monthly leadership review',
    department: 'marketing',
    date: 'Aug 28',
    time: '1:00 PM – 2:00 PM',
    type: 'Internal Meeting',
    attendees: 9,
    status: 'Completed',
    calendarEntryId: 'CAL-2026-0828',
    additionalInfo: 'Executive Lounge',
    content: 'Performance reporting for August metrics and quarterly budget approvals.',
    displayOrder: 4,
    description: 'Monthly leadership status meeting.',
    ownerEmployeeId: 'u1',
    dueAt: '2026-08-28 2:00 PM',
    linkedTaskId: 'TSK-1068'
  }
];

export const vendors: Vendor[] = [
  {
    id: 'V-1',
    name: 'Olive Tree Catering',
    category: 'Catering',
    description: 'Premier corporate catering provider specializing in summit banquets and VIP receptions.',
    notes: 'Requires 48-hour advance notice for custom dietary requests.',
    status: 'Active',
    contact: 'Nabil Darwish',
    phone: '+962 7 9000 1874',
    location: 'Amman'
  },
  {
    id: 'V-2',
    name: 'Framehouse Studio',
    category: 'Photography',
    description: 'Full-service media studio providing event coverage, live streaming, and high-res photography.',
    notes: 'Includes post-production editing within 3 business days.',
    status: 'Active',
    contact: 'Sara Habash',
    phone: '+962 7 9112 1087',
    location: 'Amman'
  },
  {
    id: 'V-3',
    name: 'Stagecraft Jordan',
    category: 'Equipment',
    description: 'High-end audio, visual, lighting, and stage rigging solutions for major tech summits.',
    notes: 'On-site technical crew available 24/7 during event dates.',
    status: 'Active',
    contact: 'Ahmad Odeh',
    phone: '+962 7 8880 2441',
    location: 'Zarqa'
  }
];

export const initialUploadedFiles: UploadedFile[] = [
  { id: 'f1', title: 'Q4 Brand Assets Package', fileName: 'brand_assets_q4.zip', fileSize: '14.5 MB', uploadedAt: '2026-09-10', fileType: 'application/zip' },
  { id: 'f2', title: 'Summit Technical Floorplan', fileName: 'summit_layout.pdf', fileSize: '3.2 MB', uploadedAt: '2026-09-08', fileType: 'application/pdf' },
  { id: 'f3', title: 'Client Portal Architecture v2', fileName: 'portal_arch_diagram.png', fileSize: '1.9 MB', uploadedAt: '2026-09-05', fileType: 'image/png' }
];

export const initialAdminAccounts: AdminAccount[] = [
  { id: 'adm-1', email: 'rana@asquare.co', status: 'verified', createdAt: '2026-09-01' },
  { id: 'adm-2', email: 'ops.manager@asquare.co', status: 'pending', createdAt: '2026-09-11' },
  { id: 'adm-3', email: 'tech.lead@asquare.co', status: 'pending', createdAt: '2026-09-11' }
];

export const initialChatMessages: ChatMessage[] = [
  { id: 'msg-1', sender: 'Omar Khalil', text: 'Hello Salsaabiel, the latest Client Portal security audit is ready for review.', timestamp: '10:15 AM' },
  { id: 'msg-2', sender: 'Salsaabiel Derbas', text: 'Excellent! Can you attach the detailed report file here?', timestamp: '10:18 AM' },
  { id: 'msg-3', sender: 'Omar Khalil', text: 'Here is the full report document.', attachedFile: { name: 'Portal_Audit_2026.pdf', size: '2.4 MB' }, timestamp: '10:20 AM' }
];
