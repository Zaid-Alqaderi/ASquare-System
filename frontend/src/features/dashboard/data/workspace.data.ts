import type { Meeting, Project, Task, User, Vendor } from '@/shared/types';
export const users:User[]=[
 {id:'u1',name:'Salsaabiel Derbas',initials:'SD',email:'rana@asquare.co',role:'ADMIN',department:'marketing',title:'Operations Director',points:942,workNumber:'WN-1001',bio:'Operations Director with experience in brand strategy and cross-functional team leadership.',skills:[{id:'s1',skillName:'Operations Management',displayOrder:1}]},
 {id:'u2',name:'Omar Khalil',initials:'OK',email:'omar@asquare.co',role:'DEPARTMENT_MANAGER',department:'it',title:'IT Department Manager',points:885,workNumber:'WN-1002',bio:'Senior Tech Lead specializing in cloud infrastructure and client portal engineering.',skills:[{id:'s2',skillName:'System Architecture',displayOrder:1}]},
 {id:'u3',name:'Maya Nasser',initials:'MN',email:'maya@asquare.co',role:'EMPLOYEE',department:'marketing',title:'Senior Content Strategist',points:716,workNumber:'WN-1003',bio:'Creative Copywriter and Content Strategist managing multi-channel media distribution.',skills:[{id:'s3',skillName:'Content Marketing',displayOrder:1}]},
 {id:'u4',name:'Tariq Saleh',initials:'TS',email:'tariq@asquare.co',role:'EMPLOYEE',department:'events',title:'Event Producer',points:652,leave:'Annual leave until 12 Sep',workNumber:'WN-1004',bio:'Experienced Event Producer handling vendor coordination and venue production.',skills:[{id:'s4',skillName:'Event Production',displayOrder:1}]},
 {id:'u5',name:'Lina Ayyad',initials:'LA',email:'lina@asquare.co',role:'FREELANCER',department:'events',title:'Freelance Designer',points:428,workNumber:'WN-1005',bio:'Freelance UI/UX and Visual Identity Designer for digital media.',skills:[{id:'s5',skillName:'UI/UX Design',displayOrder:1}]}
];
export const tasks:Task[]=[
 {id:'TSK-1082',title:'Approve Q4 campaign media plan',department:'marketing',assignee:'Maya Nasser',project:'Q4 Brand Campaign',priority:'High',deadline:'Today, 4:00 PM',status:'In Progress',viewed:true},
 {id:'TSK-1079',title:'Finalize venue technical checklist',department:'events',assignee:'Tariq Saleh',project:'Amman Tech Summit',priority:'High',deadline:'Tomorrow',status:'Delayed',viewed:true},
 {id:'TSK-1075',title:'Review client portal security audit',department:'it',assignee:'Omar Khalil',project:'Client Portal v2',priority:'Medium',deadline:'Sep 05',status:'Approved',viewed:true},
 {id:'TSK-1071',title:'Prepare social content calendar',department:'marketing',assignee:'Lina Ayyad',project:'Q4 Brand Campaign',priority:'Medium',deadline:'Sep 06',status:'Added',viewed:false},
 {id:'TSK-1068',title:'Confirm catering service order',department:'events',assignee:'Tariq Saleh',project:'Amman Tech Summit',priority:'Low',deadline:'Aug 29',status:'Done',viewed:true}
];
export const projects:Project[]=[
 {id:'PRJ-01',name:'Q4 Brand Campaign',department:'marketing',manager:'Salsaabiel Derbas',deadline:'Oct 15, 2026',progress:72,status:'Active',team:8},
 {id:'PRJ-02',name:'Client Portal v2',department:'it',manager:'Omar Khalil',deadline:'Nov 02, 2026',progress:48,status:'Active',team:6},
 {id:'PRJ-03',name:'Amman Tech Summit',department:'events',manager:'Tariq Saleh',deadline:'Sep 24, 2026',progress:84,status:'Active',team:12},
 {id:'PRJ-04',name:'Website Accessibility Refresh',department:'it',manager:'Omar Khalil',deadline:'Dec 11, 2026',progress:18,status:'Planning',team:4}
];
export const meetings:Meeting[]=[
 {id:'MET-22',title:'Brand campaign alignment',department:'marketing',date:'Today',time:'10:30 AM – 11:15 AM',type:'Department Meeting',attendees:7,status:'Upcoming',project:'Q4 Brand Campaign',calendarEntryId:'CAL-2026-0901',additionalInfo:'Main Boardroom',content:'Review Q4 brand assets.',displayOrder:1,description:'Executive alignment meeting.',ownerEmployeeId:'u1',dueAt:'2026-09-15 11:15 AM',linkedTaskId:'TSK-1082'},
 {id:'MET-23',title:'Client Portal design review',department:'it',date:'Today',time:'2:00 PM – 3:00 PM',type:'Project Meeting',attendees:5,status:'Upcoming',project:'Client Portal v2',calendarEntryId:'CAL-2026-0902',additionalInfo:'Virtual Call',content:'Evaluate security audit requirements.',displayOrder:2,description:'Technical architecture review.',ownerEmployeeId:'u2',dueAt:'2026-09-15 3:00 PM',linkedTaskId:'TSK-1075'},
 {id:'MET-24',title:'Venue walkthrough',department:'events',date:'Sep 03',time:'9:00 AM – 11:00 AM',type:'On-site Meeting',attendees:4,status:'Upcoming',project:'Amman Tech Summit',calendarEntryId:'CAL-2026-0903',additionalInfo:'Amman Convention Center',content:'Review audio-visual setup.',displayOrder:3,description:'Technical walkthrough.',ownerEmployeeId:'u4',dueAt:'2026-09-18 11:00 AM',linkedTaskId:'TSK-1079'},
 {id:'MET-19',title:'Monthly leadership review',department:'marketing',date:'Aug 28',time:'1:00 PM – 2:00 PM',type:'Internal Meeting',attendees:9,status:'Completed',calendarEntryId:'CAL-2026-0828',additionalInfo:'Executive Lounge',content:'Review August metrics.',displayOrder:4,description:'Monthly leadership meeting.',ownerEmployeeId:'u1',dueAt:'2026-08-28 2:00 PM',linkedTaskId:'TSK-1068'}
];
export const vendors:Vendor[]=[
 {id:'V-1',name:'Olive Tree Catering',category:'Catering',description:'Corporate catering provider.',notes:'Requires 48-hour advance notice.',contact:'Nabil Darwish',phone:'+962 7 9000 1874',location:'Amman',status:'Active'},
 {id:'V-2',name:'Framehouse Studio',category:'Photography',description:'Event coverage and photography studio.',notes:'Post-production within 3 business days.',contact:'Sara Habash',phone:'+962 7 9112 1087',location:'Amman',status:'Active'},
 {id:'V-3',name:'Stagecraft Jordan',category:'Equipment',description:'Audio, visual, lighting, and stage solutions.',notes:'Technical crew available during event dates.',contact:'Ahmad Odeh',phone:'+962 7 8880 2441',location:'Zarqa',status:'Active'}
];
