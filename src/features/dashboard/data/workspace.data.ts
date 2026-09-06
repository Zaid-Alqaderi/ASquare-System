import type { Expense, Meeting, Project, Task, User, Vendor } from '@/shared/types';
export const users:User[]=[
 {id:'u1',name:'Salsaabiel Derbas',initials:'SD',email:'rana@asquare.co',role:'ADMIN',department:'marketing',title:'Operations Director',points:942},
 {id:'u2',name:'Omar Khalil',initials:'OK',email:'omar@asquare.co',role:'DEPARTMENT_MANAGER',department:'it',title:'IT Department Manager',points:885},
 {id:'u3',name:'Maya Nasser',initials:'MN',email:'maya@asquare.co',role:'EMPLOYEE',department:'marketing',title:'Senior Content Strategist',points:716},
 {id:'u4',name:'Tariq Saleh',initials:'TS',email:'tariq@asquare.co',role:'EMPLOYEE',department:'events',title:'Event Producer',points:652,leave:'Annual leave until 12 Sep'},
 {id:'u5',name:'Lina Ayyad',initials:'LA',email:'lina@asquare.co',role:'FREELANCER',department:'events',title:'Freelance Designer',points:428}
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
 {id:'MET-22',title:'Brand campaign alignment',department:'marketing',date:'Today',time:'10:30 AM – 11:15 AM',type:'Department Meeting',attendees:7,status:'Upcoming',project:'Q4 Brand Campaign'},
 {id:'MET-23',title:'Client Portal design review',department:'it',date:'Today',time:'2:00 PM – 3:00 PM',type:'Project Meeting',attendees:5,status:'Upcoming',project:'Client Portal v2'},
 {id:'MET-24',title:'Venue walkthrough',department:'events',date:'Sep 03',time:'9:00 AM – 11:00 AM',type:'On-site Meeting',attendees:4,status:'Upcoming',project:'Amman Tech Summit'},
 {id:'MET-19',title:'Monthly leadership review',department:'marketing',date:'Aug 28',time:'1:00 PM – 2:00 PM',type:'Internal Meeting',attendees:9,status:'Completed'}
];
export const vendors:Vendor[]=[
 {id:'V-1',name:'Olive Tree Catering',category:'Catering',contact:'Nabil Darwish',phone:'+962 7 9000 1874',location:'Amman',status:'Active'},
 {id:'V-2',name:'Framehouse Studio',category:'Photography',contact:'Sara Habash',phone:'+962 7 9112 1087',location:'Amman',status:'Active'},
 {id:'V-3',name:'Stagecraft Jordan',category:'Equipment',contact:'Ahmad Odeh',phone:'+962 7 8880 2441',location:'Zarqa',status:'Active'}
];
export const expenses:Expense[]=[
 {id:'EX-1',title:'Summit venue deposit',department:'events',category:'Venue',amount:12500,date:'Aug 27, 2026',status:'Paid'},
 {id:'EX-2',title:'Paid media reserve',department:'marketing',category:'Advertising',amount:8400,date:'Sep 01, 2026',status:'Planned'},
 {id:'EX-3',title:'Infrastructure licenses',department:'it',category:'Software',amount:6100,date:'Aug 30, 2026',status:'Paid'}
];
