'use client';

import { useEffect, useRef, useState } from 'react';
import { Badge, Panel } from '@/shared/components/ui';
import { initialUploadedFiles, meetings as initialMeetings, projects, tasks, users as initialUsers, vendors as initialVendors } from '@/shared/data/mock-data';
import { Meeting, Project, Task, UploadedFile, User, Vendor } from '@/shared/types';
import { CalendarPage } from '../CalendarPage';
import { WebsiteManagement } from '../WebsiteManagement';

const t = (status: string) =>
  status === 'Delayed' || status === 'Cancelled'
    ? 'red'
    : status === 'Done' || status === 'Completed' || status === 'Paid' || status === 'Active' || status === 'In Progress' || status === 'verified'
    ? 'teal'
    : status === 'High' || status === 'pending'
    ? 'amber'
    : 'slate';

const defaultManagerForDepartment = (department: Project['department']) =>
  projects.find(project => project.department === department)?.manager ?? initialUsers[0].name;

export function FeaturePage({ page, createRequest = 0 }: { page: string; createRequest?: number; onCreateEvent?: () => void }) {
  const [fileList, setFileList] = useState<UploadedFile[]>(initialUploadedFiles);
  const [newFileTitle, setNewFileTitle] = useState('');
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const fileInputRef = useRef<HTMLInputElement | null>(null);

  const [meetingList, setMeetingList] = useState<Meeting[]>(initialMeetings);
  const [showMeetingModal, setShowMeetingModal] = useState(false);
  const [meetingFiles, setMeetingFiles] = useState<File[]>([]);
  const [newMeeting, setNewMeeting] = useState({
    title: '',
    calendarEntryId: 'CAL-' + Math.floor(1000 + Math.random() * 9000),
    additionalInfo: 'Boardroom A / Online',
    content: 'Discussion items and key decisions.',
    displayOrder: 1,
    description: 'Meeting agenda details.',
    ownerEmployeeId: 'u1',
    dueAt: '2026-09-20 02:00 PM',
    linkedTaskId: 'TSK-1082',
    date: '',
    time: '2:00 PM - 3:00 PM',
    type: 'Project Meeting',
    attendees: 5,
    department: 'marketing' as const
  });

  const [vendorList, setVendorList] = useState<Vendor[]>(initialVendors);
  const [showVendorModal, setShowVendorModal] = useState(false);
  const [newVendor, setNewVendor] = useState({
    name: '',
    category: '',
    phone: '',
    description: '',
    notes: '',
    status: 'Active' as 'Active' | 'Inactive'
  });

  const [showTaskModal, setShowTaskModal] = useState(false);
  const [taskList, setTaskList] = useState<Task[]>(tasks);
  const [newTask, setNewTask] = useState<TaskDraft>({ title: '', department: 'marketing', owner: initialUsers[0].name, project: '', deadline: '', assignedTo: [] });
  const [showProjectModal, setShowProjectModal] = useState(false);
  const [projectList, setProjectList] = useState<Project[]>(projects);
  const [newProject, setNewProject] = useState({ name: '', department: 'marketing' as Project['department'], manager: defaultManagerForDepartment('marketing'), deadline: '', team: 1 });
  const [employeeList, setEmployeeList] = useState<User[]>(initialUsers);
  const [showEmployeeModal, setShowEmployeeModal] = useState(false);
  const [newEmployee, setNewEmployee] = useState<EmployeeManagementDraft>({ name: '', email: '', department: 'marketing', title: '', workNumber: '', bio: '', role: 'EMPLOYEE' });
  const [selectedEmployee, setSelectedEmployee] = useState<User | null>(null);
  const [employeePhotos, setEmployeePhotos] = useState<Record<string, string>>({});

  useEffect(() => {
    if (createRequest === 0) return;
    if (page === 'tasks') setShowTaskModal(true);
    if (page === 'projects') setShowProjectModal(true);
  }, [createRequest, page]);

  const handleAddTask = (event: React.FormEvent) => {
    event.preventDefault();
    if (!newTask.title.trim()) return;
    setTaskList(current => [{ id: `TSK-${1083 + current.length}`, ...newTask, assignee: newTask.owner, priority: 'Medium', status: 'Added', viewed: false }, ...current]);
    setNewTask({ title: '', department: 'marketing', owner: initialUsers[0].name, project: '', deadline: '', assignedTo: [] });
    setShowTaskModal(false);
  };

  const handleAddProject = (event: React.FormEvent) => {
    event.preventDefault();
    if (!newProject.name.trim() || !newProject.manager.trim()) return;
    setProjectList(current => [{ id: `PRJ-${String(current.length + 5).padStart(2, '0')}`, ...newProject, progress: 0, status: 'Planning' }, ...current]);
    setNewProject({ name: '', department: 'marketing', manager: defaultManagerForDepartment('marketing'), deadline: '', team: 1 });
    setShowProjectModal(false);
  };

  const handleEmployeePhotoUpload = (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file || !selectedEmployee) return;
    setEmployeePhotos(current => ({ ...current, [selectedEmployee.id]: URL.createObjectURL(file) }));
  };

  const handleFileUpload = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newFileTitle.trim() || !selectedFile) return;

    const uploaded: UploadedFile = {
      id: 'f-' + (fileList.length + 1),
      title: newFileTitle,
      fileName: selectedFile.name,
      fileSize: (selectedFile.size / (1024 * 1024)).toFixed(2) + ' MB',
      uploadedAt: new Date().toISOString().split('T')[0],
      fileType: selectedFile.type || 'file'
    };

    setFileList([uploaded, ...fileList]);
    setNewFileTitle('');
    setSelectedFile(null);
    if (fileInputRef.current) fileInputRef.current.value = '';
    window.alert(`File "${uploaded.title}" uploaded successfully.`);
  };

  const handleAddVendor = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newVendor.name || !newVendor.category) return;
    const created: Vendor = {
      id: 'V-' + (vendorList.length + 1),
      ...newVendor
    };
    setVendorList([created, ...vendorList]);
    setNewVendor({ name: '', category: '', phone: '', description: '', notes: '', status: 'Active' });
    setShowVendorModal(false);
  };

  const handleAddMeeting = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newMeeting.title) return;
    const created: Meeting = {
      id: 'MET-' + (meetingList.length + 25),
      title: newMeeting.title,
      department: newMeeting.department,
      date: newMeeting.date,
      time: newMeeting.time,
      type: newMeeting.type,
      attendees: Number(newMeeting.attendees),
      status: 'Upcoming',
      calendarEntryId: newMeeting.calendarEntryId,
      additionalInfo: newMeeting.additionalInfo,
      content: newMeeting.content,
      displayOrder: Number(newMeeting.displayOrder),
      description: newMeeting.description,
      ownerEmployeeId: newMeeting.ownerEmployeeId,
      dueAt: newMeeting.dueAt,
      linkedTaskId: newMeeting.linkedTaskId,
      attachments: meetingFiles.map(file => file.name)
    };
    setMeetingList([created, ...meetingList]);
    setShowMeetingModal(false);
    setMeetingFiles([]);
    setNewMeeting({
      title: '',
      calendarEntryId: 'CAL-' + Math.floor(1000 + Math.random() * 9000),
      additionalInfo: 'Boardroom A / Online',
      content: 'Discussion items and key decisions.',
      displayOrder: 1,
      description: 'Meeting agenda details.',
      ownerEmployeeId: 'u1',
      dueAt: '2026-09-20 02:00 PM',
      linkedTaskId: 'TSK-1082',
      date: '',
      time: '2:00 PM - 3:00 PM',
      type: 'Project Meeting',
      attendees: 5,
      department: 'marketing'
    });
  };

  const handleAddManagedEmployee = (event: React.FormEvent) => {
    event.preventDefault();
    if (!newEmployee.name.trim() || !newEmployee.email.trim() || !newEmployee.title.trim() || !newEmployee.workNumber.trim()) return;
    const id = `u${employeeList.length + 1}`;
    const employee: User = {
      id,
      name: newEmployee.name.trim(),
      initials: newEmployee.name.split(' ').map(part => part[0]).join('').slice(0, 2).toUpperCase(),
      email: newEmployee.email.trim(),
      role: newEmployee.role,
      department: newEmployee.department,
      title: newEmployee.title.trim(),
      points: 0,
      workNumber: newEmployee.workNumber.trim(),
      bio: newEmployee.bio.trim(),
      skills: []
    };
    setEmployeeList(current => [employee, ...current]);
    setNewEmployee({ name: '', email: '', department: 'marketing', title: '', workNumber: '', bio: '', role: 'EMPLOYEE' });
    setShowEmployeeModal(false);
  };

  const changeEmployeeRole = (id: string, direction: 'promote' | 'demote') => {
    const roleOrder: User['role'][] = ['FREELANCER', 'EMPLOYEE', 'DEPARTMENT_MANAGER', 'MANAGEMENT', 'ADMIN'];
    setEmployeeList(current => current.map(employee => {
      if (employee.id !== id) return employee;
      const currentIndex = roleOrder.indexOf(employee.role);
      const nextIndex = direction === 'promote' ? Math.min(currentIndex + 1, roleOrder.length - 1) : Math.max(currentIndex - 1, 0);
      return { ...employee, role: roleOrder[nextIndex] };
    }));
  };

  if (page === 'tasks')
    return (
      <>
        <TaskTable rows={taskList} full onCreate={() => setShowTaskModal(true)} />
        {showTaskModal && <CreateTaskModal task={newTask} setTask={setNewTask} onSubmit={handleAddTask} onClose={() => setShowTaskModal(false)} />}
      </>
    );

  if (page === 'projects')
    return (
      <Panel title="All Projects" sub="Track delivery, ownership, and project health">
        <div className="grid gap-4 p-5 md:grid-cols-2">
          {projectList.map(p => (
            <div className="rounded-lg border border-slate-200 p-4" key={p.id}>
              <div>
                <div>
                  <p className="font-semibold">{p.name}</p>
                  <p className="mt-1 text-xs text-slate-400">{p.manager}</p>
                </div>
              </div>
              <div className="mt-4 flex justify-between text-xs text-slate-400">
                <span>{p.team} team members</span>
                <span>Due {p.deadline}</span>
              </div>
            </div>
          ))}
        </div>
        {showProjectModal && <CreateProjectModal project={newProject} setProject={setNewProject} onSubmit={handleAddProject} onClose={() => setShowProjectModal(false)} />}
      </Panel>
    );

  if (page === 'calendar') return <CalendarPage />;

  if (page === 'meetings')
    return (
      <div className="space-y-6">
        <Panel
          title="Meeting Details"
          sub="Comprehensive meeting agenda, IDs, assignments, and linked task information"
          action={
            <button
              type="button"
              onClick={() => setShowMeetingModal(true)}
              className="rounded-lg bg-brand-700 px-3 py-1.5 text-xs font-semibold text-white hover:bg-brand-600"
            >
              + Add Meeting Details
            </button>
          }
        >
          <div className="divide-y divide-slate-100 p-5">
            {meetingList.map(m => (
              <div key={m.id} className="mb-4 rounded-xl border border-slate-200 p-5 shadow-sm">
                <div className="flex flex-wrap items-start justify-between gap-2 border-b pb-3">
                  <div>
                    <h3 className="text-base font-bold text-slate-900">{m.title}</h3>
                    <p className="text-xs text-slate-400">
                      {m.type} · {m.time} ({m.date})
                    </p>
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="rounded bg-brand-50 px-2 py-1 text-[11px] font-mono text-brand-700">
                      Order: #{m.displayOrder}
                    </span>
                    <Badge tone={t(m.status) as never}>{m.status}</Badge>
                  </div>
                </div>

                <div className="mt-4 grid gap-4 text-xs sm:grid-cols-2 lg:grid-cols-3">
                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">Calendar Entry ID</span>
                    <span className="mt-1 block font-mono text-brand-700">{m.calendarEntryId}</span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">Owner Employee ID</span>
                    <span className="mt-1 block font-mono text-slate-800">{m.ownerEmployeeId}</span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">Linked Task ID</span>
                    <span className="mt-1 block font-mono text-brand-700">{m.linkedTaskId}</span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">Due At</span>
                    <span className="mt-1 block text-slate-800">{m.dueAt}</span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3 sm:col-span-2">
                    <span className="block font-semibold text-slate-500">Additional Info</span>
                    <span className="mt-1 block text-slate-800">{m.additionalInfo}</span>
                  </div>
                </div>

                <div className="mt-4 space-y-2 text-xs">
                  <div>
                    <span className="font-semibold text-slate-600">Description: </span>
                    <p className="mt-0.5 text-slate-700">{m.description}</p>
                  </div>
                  <div>
                    <span className="font-semibold text-slate-600">Content: </span>
                    <p className="mt-0.5 rounded-md bg-slate-50 p-2.5 text-slate-700">{m.content}</p>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </Panel>

        {showMeetingModal && (
          <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
            <div className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-xl bg-white p-6 shadow-2xl">
              <div className="flex items-center justify-between border-b pb-3">
                <h3 className="text-base font-semibold text-slate-900">Add New Meeting Details</h3>
                <button type="button" onClick={() => setShowMeetingModal(false)} className="text-slate-400 hover:text-slate-600">
                  ✕
                </button>
              </div>
              <form onSubmit={handleAddMeeting} className="mt-4 space-y-3 text-xs">
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Meeting Title</label>
                  <input
                    type="text"
                    required
                    value={newMeeting.title}
                    onChange={e => setNewMeeting({ ...newMeeting, title: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Meeting date</label>
                  <input
                    type="date"
                    required
                    value={newMeeting.date}
                    onChange={e => setNewMeeting({ ...newMeeting, date: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Description</label>
                  <textarea
                    rows={2}
                    value={newMeeting.description}
                    onChange={e => setNewMeeting({ ...newMeeting, description: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Files</label>
                  <input
                    ref={fileInputRef}
                    type="file"
                    multiple
                    onChange={e => setMeetingFiles(Array.from(e.target.files ?? []))}
                    className="w-full rounded border p-2 text-xs outline-none focus:border-brand-500"
                  />
                  {meetingFiles.length > 0 && <p className="mt-1 text-slate-500">{meetingFiles.map(file => file.name).join(', ')}</p>}
                </div>
                <div className="flex justify-end gap-2 pt-2">
                  <button
                    type="button"
                    onClick={() => setShowMeetingModal(false)}
                    className="rounded border px-4 py-2 font-medium text-slate-600 hover:bg-slate-50"
                  >
                    Cancel
                  </button>
                  <button type="submit" className="rounded bg-brand-700 px-4 py-2 font-semibold text-white hover:bg-brand-600">
                    Save Meeting Details
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}
      </div>
    );

  if (page === 'employees' && selectedEmployee)
    return (
      <EmployeeProfileScreen
        employee={selectedEmployee}
        photoUrl={employeePhotos[selectedEmployee.id]}
        onBack={() => setSelectedEmployee(null)}
        onPhotoUpload={handleEmployeePhotoUpload}
      />
    );

  if (page === 'employees')
    return (
      <Panel title="Employee Profiles" sub="Directory of employees managed through the Employment Portal">
        <div className="overflow-x-auto">
          <table className="w-full min-w-[760px]">
            <thead className="table-head">
              <tr>
                <th className="px-5 py-3">Employee</th>
                <th>Department</th>
                <th>Work Number</th>
                <th>Title & Role</th>
                <th>Skills</th>
              </tr>
            </thead>
            <tbody>
              {employeeList.map(u => (
                <tr
                  className="cursor-pointer border-b border-slate-100 transition hover:bg-brand-50/40"
                  key={u.id}
                  onClick={() => setSelectedEmployee(u)}
                  onKeyDown={event => {
                    if (event.key === 'Enter' || event.key === ' ') setSelectedEmployee(u);
                  }}
                  role="button"
                  tabIndex={0}
                >
                  <td className="px-5 py-4">
                    <div className="flex items-center gap-3">
                      <EmployeePhoto employee={u} photoUrl={employeePhotos[u.id]} />
                      <div>
                        <p className="font-semibold text-slate-900">{u.name}</p>
                        <p className="text-xs text-slate-400">{u.email}</p>
                      </div>
                    </div>
                  </td>
                  <td className="text-xs font-medium capitalize text-slate-700">{u.department}</td>
                  <td className="font-mono text-xs text-slate-700">{u.workNumber}</td>
                  <td className="text-xs text-slate-600">{u.title}</td>
                  <td>
                    <div className="flex flex-wrap gap-1">
                      {u.skills.map(s => (
                        <span key={s.id} className="rounded bg-brand-50 px-2 py-0.5 text-[10px] text-brand-700">
                          {s.skillName} (#{s.displayOrder})
                        </span>
                      ))}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </Panel>
    );

  if (page === 'vendors')
    return (
      <div className="space-y-6">
        <Panel
          title="Vendors Directory"
          sub="Company vendors, service providers, categories, descriptions, notes and status"
          action={
            <button
              type="button"
              onClick={() => setShowVendorModal(true)}
              className="rounded-lg bg-brand-700 px-3 py-1.5 text-xs font-semibold text-white hover:bg-brand-600"
            >
              + Add New Vendor
            </button>
          }
        >
          <div className="grid gap-4 p-5 md:grid-cols-2 xl:grid-cols-3">
            {vendorList.map(v => (
              <div className="rounded-xl border border-slate-200 p-5 shadow-sm" key={v.id}>
                <div className="flex items-center justify-between">
                  <h3 className="font-bold text-slate-900">{v.name}</h3>
                  <Badge tone={v.status === 'Active' ? 'teal' : 'slate'}>{v.status}</Badge>
                </div>
                <p className="mt-1.5 inline-block rounded bg-brand-50 px-2.5 py-1 text-xs font-semibold text-brand-700">
                  {v.category}
                </p>

                <div className="mt-4 space-y-2 text-xs">
                  <div>
                    <span className="font-semibold text-slate-600">Description: </span>
                    <p className="mt-0.5 text-slate-500">{v.description}</p>
                  </div>
                  <div>
                    <span className="font-semibold text-slate-600">Notes: </span>
                    <p className="mt-0.5 text-slate-500">{v.notes}</p>
                  </div>
                </div>

                {(v.contact || v.phone) && (
                  <div className="mt-4 border-t pt-3 text-xs text-slate-400 space-y-0.5">
                    {v.contact && <p>Contact: {v.contact}</p>}
                    <p>Phone: {v.phone || 'Not provided'}</p>
                  </div>
                )}
              </div>
            ))}
          </div>
        </Panel>

        {showVendorModal && (
          <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
            <div className="w-full max-w-md rounded-xl bg-white p-6 shadow-2xl">
              <div className="flex items-center justify-between border-b pb-3">
                <h3 className="text-base font-semibold text-slate-900">Add Vendor</h3>
                <button type="button" onClick={() => setShowVendorModal(false)} className="text-slate-400 hover:text-slate-600">
                  ✕
                </button>
              </div>
              <form onSubmit={handleAddVendor} className="mt-4 space-y-3 text-xs">
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Name</label>
                  <input
                    type="text"
                    required
                    value={newVendor.name}
                    onChange={e => setNewVendor({ ...newVendor, name: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Category</label>
                  <input
                    type="text"
                    required
                    value={newVendor.category}
                    onChange={e => setNewVendor({ ...newVendor, category: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Phone number</label>
                  <input
                    type="tel"
                    required
                    placeholder="+962 7 9000 0000"
                    value={newVendor.phone}
                    onChange={e => setNewVendor({ ...newVendor, phone: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Description</label>
                  <textarea
                    rows={2}
                    value={newVendor.description}
                    onChange={e => setNewVendor({ ...newVendor, description: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Notes</label>
                  <textarea
                    rows={2}
                    value={newVendor.notes}
                    onChange={e => setNewVendor({ ...newVendor, notes: e.target.value })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">Status</label>
                  <select
                    value={newVendor.status}
                    onChange={e => setNewVendor({ ...newVendor, status: e.target.value as 'Active' | 'Inactive' })}
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  >
                    <option value="Active">Active</option>
                    <option value="Inactive">Inactive</option>
                  </select>
                </div>
                <div className="flex justify-end gap-2 pt-2">
                  <button
                    type="button"
                    onClick={() => setShowVendorModal(false)}
                    className="rounded border px-4 py-2 font-medium text-slate-600 hover:bg-slate-50"
                  >
                    Cancel
                  </button>
                  <button type="submit" className="rounded bg-brand-700 px-4 py-2 font-semibold text-white hover:bg-brand-600">
                    Save Vendor
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}
      </div>
    );

  if (page === 'files')
    return (
      <div className="space-y-6">
        <Panel title="Files Repository" sub="Upload files with a title specification">
          <div className="p-6">
            <form onSubmit={handleFileUpload} className="mb-6 rounded-xl border border-slate-200 bg-slate-50/50 p-5">
              <h3 className="mb-3 text-sm font-semibold text-slate-800">Upload New File</h3>
              <div className="grid gap-4 md:grid-cols-[1fr_1fr_auto] items-end">
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-700">File Title</label>
                  <input
                    type="text"
                    required
                    placeholder="Enter file title…"
                    value={newFileTitle}
                    onChange={e => setNewFileTitle(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white p-2.5 text-xs text-slate-900 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-700">Choose File</label>
                  <input
                    type="file"
                    required
                    onChange={e => setSelectedFile(e.target.files?.[0] || null)}
                    className="w-full text-xs text-slate-600 file:mr-3 file:rounded-lg file:border-0 file:bg-brand-50 file:px-3 file:py-2 file:text-xs file:font-semibold file:text-brand-700 hover:file:bg-brand-100"
                  />
                </div>
                <button
                  type="submit"
                  className="rounded-lg bg-brand-700 px-5 py-2.5 text-xs font-semibold text-white transition hover:bg-brand-600"
                >
                  Upload File
                </button>
              </div>
            </form>

            <div className="overflow-x-auto">
              <table className="w-full min-w-[640px]">
                <thead className="table-head">
                  <tr>
                    <th className="px-5 py-3">Title</th>
                    <th>File Name</th>
                    <th>Size</th>
                    <th>Uploaded Date</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {fileList.map(f => (
                    <tr key={f.id} className="border-b border-slate-100">
                      <td className="px-5 py-4 font-semibold text-slate-900">{f.title}</td>
                      <td className="text-xs font-mono text-slate-600">{f.fileName}</td>
                      <td className="text-xs text-slate-500">{f.fileSize}</td>
                      <td className="text-xs text-slate-400">{f.uploadedAt}</td>
                      <td>
                        <button
                          type="button"
                          onClick={() => alert(`Downloading file: ${f.fileName}`)}
                          className="text-xs font-semibold text-brand-600 hover:underline"
                        >
                          Download 🡇
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </Panel>
      </div>
    );

  if (page === 'admin-accounts')
    return (
      <div className="space-y-6">
        <Panel title="Employment Profiles" sub="Manage employee records, roles, departments, and employment access.">
          <div className="p-6">
            <div className="mb-6 flex items-center justify-between gap-3">
              <p className="text-sm text-slate-500">Employee management portal</p>
              <button type="button" onClick={() => setShowEmployeeModal(true)} className="rounded-lg bg-brand-700 px-4 py-2.5 text-xs font-semibold text-white hover:bg-brand-600">+ Add Employee</button>
            </div>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[900px]">
                <thead className="table-head">
                  <tr>
                    <th className="px-5 py-3">Employee</th>
                    <th>Department</th>
                    <th>Title</th>
                    <th>Role</th>
                    <th>Management</th>
                  </tr>
                </thead>
                <tbody>
                  {employeeList.map(employee => (
                    <tr key={employee.id} className="border-b border-slate-100">
                      <td className="px-5 py-4"><p className="font-semibold text-slate-900">{employee.name}</p><p className="text-xs text-slate-400">{employee.email}</p></td>
                      <td className="text-xs capitalize text-slate-600">{employee.department}</td>
                      <td className="text-xs text-slate-600">{employee.title}</td>
                      <td><Badge tone={employee.role === 'ADMIN' || employee.role === 'MANAGEMENT' ? 'teal' : 'slate'}>{employee.role}</Badge></td>
                      <td>
                        <div className="flex gap-2"><button type="button" onClick={() => changeEmployeeRole(employee.id, 'promote')} disabled={employee.role === 'ADMIN'} className="rounded-md bg-brand-700 px-2.5 py-1.5 text-[11px] font-semibold text-white disabled:cursor-not-allowed disabled:opacity-40">Promote</button><button type="button" onClick={() => changeEmployeeRole(employee.id, 'demote')} disabled={employee.role === 'FREELANCER'} className="rounded-md border border-slate-300 px-2.5 py-1.5 text-[11px] font-semibold text-slate-600 disabled:cursor-not-allowed disabled:opacity-40">Demote</button></div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {showEmployeeModal && <EmployeeManagementModal employee={newEmployee} setEmployee={setNewEmployee} onSubmit={handleAddManagedEmployee} onClose={() => setShowEmployeeModal(false)} />}
          </div>
        </Panel>
      </div>
    );

  if (page === 'website-management') return <WebsiteManagement />;

  return (
    <Panel
      title={page === 'content' ? 'Website Content' : page === 'careers' ? 'Careers & Applications' : 'Services'}
      sub="Workspace module ready for system operations"
    >
      <div className="p-8 text-center">
        <div className="mx-auto grid h-12 w-12 place-items-center rounded-xl bg-brand-50 text-xl text-brand-700">⌘</div>
        <h3 className="mt-4 font-semibold">Manage Workspace Content</h3>
        <p className="mx-auto mt-2 max-w-md text-sm leading-6 text-slate-500">
          This module is active and connected to the A Square core system.
        </p>
      </div>
    </Panel>
  );
}
function TaskTable({ rows, full = false, onCreate }: { rows: Task[]; full?: boolean; onCreate?: () => void }) {
  return (
    <Panel
      title={full ? 'Task Management' : 'Department Tasks'}
      action={onCreate ? <button type="button" onClick={onCreate} className="text-xs font-semibold text-brand-600">New task</button> : <button type="button" className="text-xs font-semibold text-brand-600">Filter</button>}
    >
      <div className="overflow-x-auto">
        <table className="w-full min-w-[720px]">
          <thead className="table-head">
            <tr>
              <th className="px-5 py-3">Task</th>
              <th>Department</th>
              <th>Owner</th>
              <th>Assigned to</th>
              <th>Deadline</th>
            </tr>
          </thead>
          <tbody>
            {rows.map(x => (
              <tr className="border-b border-slate-50 last:border-0" key={x.id}>
                <td className="px-5 py-4">
                  <p className="font-medium">{x.title}</p>
                  <p className="text-xs text-slate-400">{x.id} · {x.project}</p>
                </td>
                <td className="text-xs">{x.department.toUpperCase()}</td>
                <td>{x.assignee}</td>
                <td className="text-xs">{x.assignedTo?.join(', ') || '—'}</td>
                <td className="text-xs text-slate-500">{x.deadline}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Panel>
  );
}
type TaskDraft = { title: string; department: Task['department']; owner: string; project: string; deadline: string; assignedTo: string[] };
type ProjectDraft = { name: string; department: Project['department']; manager: string; deadline: string; team: number };
type EmployeeManagementDraft = { name: string; email: string; department: User['department']; title: string; workNumber: string; bio: string; role: User['role'] };

function EmployeePhoto({ employee, photoUrl }: { employee: User; photoUrl?: string }) {
  return photoUrl ? (
    <img src={photoUrl} alt={`${employee.name} profile`} className="h-10 w-10 rounded-full object-cover" />
  ) : (
    <Avatar name={employee.name} initials={employee.initials} />
  );
}

function EmployeeManagementModal({ employee, setEmployee, onSubmit, onClose }: { employee: EmployeeManagementDraft; setEmployee: (employee: EmployeeManagementDraft) => void; onSubmit: (event: React.FormEvent) => void; onClose: () => void }) {
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
      <div className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-xl bg-white p-6 shadow-2xl">
        <div className="flex items-center justify-between border-b pb-3"><h3 className="text-base font-semibold text-slate-900">Add Employee</h3><button type="button" onClick={onClose} className="text-slate-400 hover:text-slate-600">x</button></div>
        <form onSubmit={onSubmit} className="mt-4 space-y-3 text-xs">
          <div className="grid grid-cols-2 gap-3"><label className="font-medium text-slate-700">Full name<input required value={employee.name} onChange={event => setEmployee({ ...employee, name: event.target.value })} className="mt-1 w-full rounded border p-2" /></label><label className="font-medium text-slate-700">Email<input required type="email" value={employee.email} onChange={event => setEmployee({ ...employee, email: event.target.value })} className="mt-1 w-full rounded border p-2" /></label></div>
          <div className="grid grid-cols-2 gap-3"><label className="font-medium text-slate-700">Department<select value={employee.department} onChange={event => setEmployee({ ...employee, department: event.target.value as User['department'] })} className="mt-1 w-full rounded border p-2"><option value="marketing">Marketing</option><option value="it">IT</option><option value="events">Events</option></select></label><label className="font-medium text-slate-700">Role<select value={employee.role} onChange={event => setEmployee({ ...employee, role: event.target.value as User['role'] })} className="mt-1 w-full rounded border p-2"><option value="EMPLOYEE">Employee</option><option value="DEPARTMENT_MANAGER">Department Manager</option><option value="MANAGEMENT">Management</option><option value="ADMIN">Administrator</option><option value="FREELANCER">Freelancer</option></select></label></div>
          <div className="grid grid-cols-2 gap-3"><label className="font-medium text-slate-700">Job title<input required value={employee.title} onChange={event => setEmployee({ ...employee, title: event.target.value })} className="mt-1 w-full rounded border p-2" /></label><label className="font-medium text-slate-700">Work number<input required value={employee.workNumber} onChange={event => setEmployee({ ...employee, workNumber: event.target.value })} className="mt-1 w-full rounded border p-2" /></label></div>
          <label className="block font-medium text-slate-700">Professional biography<textarea rows={3} value={employee.bio} onChange={event => setEmployee({ ...employee, bio: event.target.value })} className="mt-1 w-full rounded border p-2" /></label>
          <div className="flex justify-end gap-2 pt-2"><button type="button" onClick={onClose} className="rounded border px-4 py-2 text-slate-600">Cancel</button><button type="submit" className="rounded bg-brand-700 px-4 py-2 font-semibold text-white">Add Employee</button></div>
        </form>
      </div>
    </div>
  );
}
function EmployeeProfileScreen({ employee, photoUrl, onBack, onPhotoUpload }: { employee: User; photoUrl?: string; onBack: () => void; onPhotoUpload: (event: React.ChangeEvent<HTMLInputElement>) => void }) {
  return (
    <div className="space-y-5">
      <button type="button" onClick={onBack} className="text-sm font-semibold text-brand-700 hover:text-brand-600">← Back to employees</button>
      <Panel title="Employee Profile" sub="Profile information managed through the Employment Portal">
        <div className="flex flex-col gap-6 p-6 sm:flex-row sm:items-start">
          <div className="shrink-0">
            {photoUrl ? (
              <img src={photoUrl} alt={`${employee.name} profile`} className="h-28 w-28 rounded-2xl object-cover shadow-sm" />
            ) : (
              <div className="grid h-28 w-28 place-items-center rounded-2xl bg-brand-50 text-3xl font-bold text-brand-700">{employee.initials}</div>
            )}
            <label className="mt-3 block cursor-pointer text-center text-xs font-semibold text-brand-700 hover:text-brand-600">
              Upload photo
              <input type="file" accept="image/*" onChange={onPhotoUpload} className="sr-only" />
            </label>
          </div>
          <div className="min-w-0 flex-1">
            <h2 className="text-2xl font-bold text-slate-900">{employee.name}</h2>
            <p className="mt-1 text-sm text-slate-500">{employee.title}</p>
            <div className="mt-5 grid gap-3 text-sm sm:grid-cols-2">
              <div className="rounded-lg bg-slate-50 p-3"><span className="block text-xs font-semibold text-slate-500">Department</span><span className="mt-1 block capitalize text-slate-800">{employee.department}</span></div>
              <div className="rounded-lg bg-slate-50 p-3"><span className="block text-xs font-semibold text-slate-500">Work number</span><span className="mt-1 block text-slate-800">{employee.workNumber}</span></div>
              <div className="rounded-lg bg-slate-50 p-3"><span className="block text-xs font-semibold text-slate-500">Email</span><span className="mt-1 block break-words text-slate-800">{employee.email}</span></div>
              <div className="rounded-lg bg-slate-50 p-3"><span className="block text-xs font-semibold text-slate-500">Role</span><span className="mt-1 block text-slate-800">{employee.role}</span></div>
            </div>
            <div className="mt-5">
              <h3 className="text-sm font-bold text-slate-800">Professional biography</h3>
              <p className="mt-2 text-sm leading-6 text-slate-600">{employee.bio}</p>
            </div>
            <div className="mt-5">
              <h3 className="text-sm font-bold text-slate-800">Skills</h3>
              <div className="mt-2 flex flex-wrap gap-2">{employee.skills.map(skill => <span key={skill.id} className="rounded bg-brand-50 px-2.5 py-1 text-xs text-brand-700">{skill.skillName}</span>)}</div>
            </div>
          </div>
        </div>
      </Panel>
    </div>
  );
}
function ModalShell({ title, children, onClose }: { title: string; children: React.ReactNode; onClose: () => void }) {
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
      <div className="max-h-[90vh] w-full max-w-lg overflow-y-auto rounded-xl bg-white p-6 shadow-2xl">
        <div className="flex items-center justify-between border-b pb-3">
          <h3 className="text-base font-semibold text-slate-900">{title}</h3>
          <button type="button" onClick={onClose} className="text-slate-400 hover:text-slate-600">x</button>
        </div>
        {children}
      </div>
    </div>
  );
}

function CreateTaskModal({ task, setTask, onSubmit, onClose }: { task: TaskDraft; setTask: (task: TaskDraft) => void; onSubmit: (event: React.FormEvent) => void; onClose: () => void }) {
  const departmentProjects = projects.filter(project => project.department === task.department);
  const departmentMembers = initialUsers.filter(user => user.department === task.department);

  return (
    <ModalShell title="Create task" onClose={onClose}>
      <form onSubmit={onSubmit} className="mt-4 space-y-3 text-xs">
        <label className="block font-medium text-slate-700">Task title<input required value={task.title} onChange={event => setTask({ ...task, title: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" /></label>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">Department<select value={task.department} onChange={event => setTask({ ...task, department: event.target.value as Task['department'], project: '' })} className="mt-1 w-full rounded border p-2"><option value="marketing">Marketing</option><option value="it">IT</option><option value="events">Event Planning</option></select></label>
          <label className="font-medium text-slate-700">Owner<input readOnly value={task.owner} className="mt-1 w-full rounded border bg-slate-50 p-2 text-slate-500 outline-none" /></label>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">Project<select value={task.project} onChange={event => setTask({ ...task, project: event.target.value })} className="mt-1 w-full rounded border p-2"><option value="">No project</option>{departmentProjects.map(project => <option key={project.id} value={project.name}>{project.name}</option>)}</select></label>
          <label className="font-medium text-slate-700">Deadline<input type="date" value={task.deadline} onChange={event => setTask({ ...task, deadline: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" /></label>
        </div>
        <label className="block font-medium text-slate-700">Assigned to<select multiple value={task.assignedTo} onChange={event => setTask({ ...task, assignedTo: Array.from(event.target.selectedOptions, option => option.value) })} className="mt-1 min-h-24 w-full rounded border p-2 outline-none focus:border-brand-500">{departmentMembers.map(member => <option key={member.id} value={member.name}>{member.name}</option>)}</select></label>
        <div className="flex justify-end gap-2 pt-2"><button type="button" onClick={onClose} className="rounded border px-4 py-2 text-slate-600">Cancel</button><button type="submit" className="rounded bg-brand-700 px-4 py-2 font-semibold text-white">Create task</button></div>
      </form>
    </ModalShell>
  );
}

function CreateProjectModal({ project, setProject, onSubmit, onClose }: { project: ProjectDraft; setProject: (project: ProjectDraft) => void; onSubmit: (event: React.FormEvent) => void; onClose: () => void }) {
  return (
    <ModalShell title="Create project" onClose={onClose}>
      <form onSubmit={onSubmit} className="mt-4 space-y-3 text-xs">
        <label className="block font-medium text-slate-700">Project name<input required value={project.name} onChange={event => setProject({ ...project, name: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" /></label>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">Department<select value={project.department} onChange={event => { const department = event.target.value as Project['department']; setProject({ ...project, department, manager: defaultManagerForDepartment(department) }); }} className="mt-1 w-full rounded border p-2"><option value="marketing">Marketing</option><option value="it">IT</option><option value="events">Event Planning</option></select></label>
          <label className="font-medium text-slate-700">Manager<input required readOnly value={project.manager} className="mt-1 w-full rounded border bg-slate-50 p-2 text-slate-500 outline-none" /></label>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">Deadline<input required type="date" value={project.deadline} onChange={event => setProject({ ...project, deadline: event.target.value })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" /></label>
          <label className="font-medium text-slate-700">Team members<input required type="number" min="1" value={project.team} onChange={event => setProject({ ...project, team: Number(event.target.value) })} className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500" /></label>
        </div>
        <div className="flex justify-end gap-2 pt-2"><button type="button" onClick={onClose} className="rounded border px-4 py-2 text-slate-600">Cancel</button><button type="submit" className="rounded bg-brand-700 px-4 py-2 font-semibold text-white">Create project</button></div>
      </form>
    </ModalShell>
  );
}

