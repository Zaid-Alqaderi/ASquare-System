"use client";

import { useEffect, useState } from "react";
import { Badge, Panel } from "@/shared/components/ui";
import {
  initialAdminAccounts,
  initialUploadedFiles,
  meetings as initialMeetings,
  projects,
  tasks,
  users as initialUsers,
  vendors as initialVendors,
} from "@/shared/data/mock-data";
import {
  AdminAccount,
  Meeting,
  Project,
  Task,
  UploadedFile,
  User,
  Vendor,
} from "@/shared/types";
import { CalendarPage } from "../CalendarPage";
import { WebsiteManagement } from "../WebsiteManagement";

const t = (status: string) =>
  status === "Delayed" || status === "Cancelled"
    ? "red"
    : status === "Done" ||
        status === "Completed" ||
        status === "Paid" ||
        status === "Active" ||
        status === "In Progress" ||
        status === "verified"
      ? "teal"
      : status === "High" || status === "pending"
        ? "amber"
        : "slate";

export function FeaturePage({
  page,
  createRequest = 0,
}: {
  page: string;
  createRequest?: number;
  onCreateEvent?: () => void;
}) {
  const [fileList, setFileList] =
    useState<UploadedFile[]>(initialUploadedFiles);
  const [newFileTitle, setNewFileTitle] = useState("");
  const [selectedFile, setSelectedFile] = useState<File | null>(null);

  const [meetingList, setMeetingList] = useState<Meeting[]>(initialMeetings);
  const [showMeetingModal, setShowMeetingModal] = useState(false);
  const [newMeeting, setNewMeeting] = useState({
    title: "",
    calendarEntryId: "CAL-" + Math.floor(1000 + Math.random() * 9000),
    additionalInfo: "Boardroom A / Online",
    content: "Discussion items and key decisions.",
    displayOrder: 1,
    description: "Meeting agenda details.",
    ownerEmployeeId: "u1",
    dueAt: "2026-09-20 02:00 PM",
    linkedTaskId: "TSK-1082",
    date: "Today",
    time: "2:00 PM - 3:00 PM",
    type: "Project Meeting",
    attendees: 5,
    department: "marketing" as const,
  });

  const [vendorList, setVendorList] = useState<Vendor[]>(initialVendors);
  const [showVendorModal, setShowVendorModal] = useState(false);
  const [newVendor, setNewVendor] = useState({
    name: "",
    category: "",
    description: "",
    notes: "",
    status: "Active" as "Active" | "Inactive",
  });

  const [adminAccounts, setAdminAccounts] =
    useState<AdminAccount[]>(initialAdminAccounts);
  const [adminEmail, setAdminEmail] = useState("");
  const [showTaskModal, setShowTaskModal] = useState(false);
  const [taskList, setTaskList] = useState<Task[]>(tasks);
  const [newTask, setNewTask] = useState({
    title: "",
    department: "marketing" as Task["department"],
    assignee: "",
    project: "",
    deadline: "",
  });
  const [showProjectModal, setShowProjectModal] = useState(false);
  const [projectList, setProjectList] = useState<Project[]>(projects);
  const [newProject, setNewProject] = useState({
    name: "",
    department: "marketing" as Project["department"],
    manager: "",
    deadline: "",
    team: 1,
  });
  const [showEmployeeModal, setShowEmployeeModal] = useState(false);
  const [employeeList, setEmployeeList] = useState<User[]>(initialUsers);
  const [newEmployee, setNewEmployee] = useState({
    name: "",
    email: "",
    workNumber: "",
    title: "",
    bio: "",
  });

  useEffect(() => {
    if (createRequest === 0) return;
    if (page === "tasks") setShowTaskModal(true);
    if (page === "projects") setShowProjectModal(true);
    if (page === "employees") setShowEmployeeModal(true);
  }, [createRequest, page]);

  const handleAddTask = (event: React.FormEvent) => {
    event.preventDefault();
    if (!newTask.title.trim() || !newTask.assignee.trim()) return;
    setTaskList((current) => [
      {
        id: `TSK-${1083 + current.length}`,
        ...newTask,
        priority: "Medium",
        status: "Added",
        viewed: false,
      },
      ...current,
    ]);
    setNewTask({
      title: "",
      department: "marketing",
      assignee: "",
      project: "",
      deadline: "",
    });
    setShowTaskModal(false);
  };

  const handleAddProject = (event: React.FormEvent) => {
    event.preventDefault();
    if (!newProject.name.trim() || !newProject.manager.trim()) return;
    setProjectList((current) => [
      {
        id: `PRJ-${String(current.length + 5).padStart(2, "0")}`,
        ...newProject,
        progress: 0,
        status: "Planning",
      },
      ...current,
    ]);
    setNewProject({
      name: "",
      department: "marketing",
      manager: "",
      deadline: "",
      team: 1,
    });
    setShowProjectModal(false);
  };

  const handleAddEmployee = (event: React.FormEvent) => {
    event.preventDefault();
    if (
      !newEmployee.name.trim() ||
      !newEmployee.workNumber.trim() ||
      !newEmployee.bio.trim()
    )
      return;
    const id = `u${employeeList.length + 1}`;
    setEmployeeList((current) => [
      {
        id,
        initials: newEmployee.name
          .split(" ")
          .map((part) => part[0])
          .join("")
          .slice(0, 2)
          .toUpperCase(),
        name: newEmployee.name.trim(),
        email: newEmployee.email.trim(),
        role: "EMPLOYEE",
        department: "marketing",
        title: newEmployee.title.trim(),
        points: 0,
        workNumber: newEmployee.workNumber.trim(),
        bio: newEmployee.bio.trim(),
        skills: [],
      },
      ...current,
    ]);
    setNewEmployee({ name: "", email: "", workNumber: "", title: "", bio: "" });
    setShowEmployeeModal(false);
  };

  const handleFileUpload = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newFileTitle.trim() || !selectedFile) return;

    const uploaded: UploadedFile = {
      id: "f-" + (fileList.length + 1),
      title: newFileTitle,
      fileName: selectedFile.name,
      fileSize: (selectedFile.size / (1024 * 1024)).toFixed(2) + " MB",
      uploadedAt: new Date().toISOString().split("T")[0],
      fileType: selectedFile.type || "file",
    };

    setFileList([uploaded, ...fileList]);
    setNewFileTitle("");
    setSelectedFile(null);
  };

  const handleAddVendor = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newVendor.name || !newVendor.category) return;
    const created: Vendor = {
      id: "V-" + (vendorList.length + 1),
      ...newVendor,
    };
    setVendorList([created, ...vendorList]);
    setNewVendor({
      name: "",
      category: "",
      description: "",
      notes: "",
      status: "Active",
    });
    setShowVendorModal(false);
  };

  const handleAddMeeting = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newMeeting.title) return;
    const created: Meeting = {
      id: "MET-" + (meetingList.length + 25),
      title: newMeeting.title,
      department: newMeeting.department,
      date: newMeeting.date,
      time: newMeeting.time,
      type: newMeeting.type,
      attendees: Number(newMeeting.attendees),
      status: "Upcoming",
      calendarEntryId: newMeeting.calendarEntryId,
      additionalInfo: newMeeting.additionalInfo,
      content: newMeeting.content,
      displayOrder: Number(newMeeting.displayOrder),
      description: newMeeting.description,
      ownerEmployeeId: newMeeting.ownerEmployeeId,
      dueAt: newMeeting.dueAt,
      linkedTaskId: newMeeting.linkedTaskId,
    };
    setMeetingList([created, ...meetingList]);
    setShowMeetingModal(false);
    setNewMeeting({
      title: "",
      calendarEntryId: "CAL-" + Math.floor(1000 + Math.random() * 9000),
      additionalInfo: "Boardroom A / Online",
      content: "Discussion items and key decisions.",
      displayOrder: 1,
      description: "Meeting agenda details.",
      ownerEmployeeId: "u1",
      dueAt: "2026-09-20 02:00 PM",
      linkedTaskId: "TSK-1082",
      date: "Today",
      time: "2:00 PM - 3:00 PM",
      type: "Project Meeting",
      attendees: 5,
      department: "marketing",
    });
  };

  const handleCreateAdminAccount = (e: React.FormEvent) => {
    e.preventDefault();
    if (!adminEmail.trim()) return;
    const account: AdminAccount = {
      id: "adm-" + (adminAccounts.length + 1),
      email: adminEmail.trim(),
      status: "pending",
      createdAt: new Date().toISOString().split("T")[0],
    };
    setAdminAccounts([account, ...adminAccounts]);
    setAdminEmail("");
  };

  const handleVerifyAccount = (id: string) => {
    setAdminAccounts((prev) =>
      prev.map((acc) => (acc.id === id ? { ...acc, status: "verified" } : acc)),
    );
  };

  if (page === "tasks")
    return (
      <>
        <TaskTable
          rows={taskList}
          full
          onCreate={() => setShowTaskModal(true)}
        />
        {showTaskModal && (
          <CreateTaskModal
            task={newTask}
            setTask={setNewTask}
            onSubmit={handleAddTask}
            onClose={() => setShowTaskModal(false)}
          />
        )}
      </>
    );

  if (page === "projects")
    return (
      <Panel
        title="All Projects"
        sub="Track delivery, ownership, and project health"
      >
        <div className="grid gap-4 p-5 md:grid-cols-2">
          {projectList.map((p) => (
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
        {showProjectModal && (
          <CreateProjectModal
            project={newProject}
            setProject={setNewProject}
            onSubmit={handleAddProject}
            onClose={() => setShowProjectModal(false)}
          />
        )}
      </Panel>
    );

  if (page === "calendar") return <CalendarPage />;

  if (page === "meetings")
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
            {meetingList.map((m) => (
              <div
                key={m.id}
                className="mb-4 rounded-xl border border-slate-200 p-5 shadow-sm"
              >
                <div className="flex flex-wrap items-start justify-between gap-2 border-b pb-3">
                  <div>
                    <h3 className="text-base font-bold text-slate-900">
                      {m.title}
                    </h3>
                    <p className="text-xs text-slate-400">
                      {m.type} ┬╖ {m.time} ({m.date})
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
                    <span className="block font-semibold text-slate-500">
                      Calendar Entry ID
                    </span>
                    <span className="mt-1 block font-mono text-brand-700">
                      {m.calendarEntryId}
                    </span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">
                      Owner Employee ID
                    </span>
                    <span className="mt-1 block font-mono text-slate-800">
                      {m.ownerEmployeeId}
                    </span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">
                      Linked Task ID
                    </span>
                    <span className="mt-1 block font-mono text-brand-700">
                      {m.linkedTaskId}
                    </span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3">
                    <span className="block font-semibold text-slate-500">
                      Due At
                    </span>
                    <span className="mt-1 block text-slate-800">{m.dueAt}</span>
                  </div>

                  <div className="rounded-lg bg-slate-50 p-3 sm:col-span-2">
                    <span className="block font-semibold text-slate-500">
                      Additional Info
                    </span>
                    <span className="mt-1 block text-slate-800">
                      {m.additionalInfo}
                    </span>
                  </div>
                </div>

                <div className="mt-4 space-y-2 text-xs">
                  <div>
                    <span className="font-semibold text-slate-600">
                      Description:{" "}
                    </span>
                    <p className="mt-0.5 text-slate-700">{m.description}</p>
                  </div>
                  <div>
                    <span className="font-semibold text-slate-600">
                      Content:{" "}
                    </span>
                    <p className="mt-0.5 rounded-md bg-slate-50 p-2.5 text-slate-700">
                      {m.content}
                    </p>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </Panel>

        {showMeetingModal && (
          <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
            <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-2xl">
              <div className="flex items-center justify-between border-b pb-3">
                <h3 className="text-base font-semibold text-slate-900">
                  Add New Meeting Details
                </h3>
                <button
                  type="button"
                  onClick={() => setShowMeetingModal(false)}
                  className="text-slate-400 hover:text-slate-600"
                >
                  Γ£ò
                </button>
              </div>
              <form
                onSubmit={handleAddMeeting}
                className="mt-4 space-y-3 text-xs"
              >
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Meeting Title
                  </label>
                  <input
                    type="text"
                    required
                    value={newMeeting.title}
                    onChange={(e) =>
                      setNewMeeting({ ...newMeeting, title: e.target.value })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <label className="mb-1 block font-medium text-slate-700">
                      Calendar Entry ID
                    </label>
                    <input
                      type="text"
                      value={newMeeting.calendarEntryId}
                      onChange={(e) =>
                        setNewMeeting({
                          ...newMeeting,
                          calendarEntryId: e.target.value,
                        })
                      }
                      className="w-full rounded border p-2 outline-none focus:border-brand-500"
                    />
                  </div>
                  <div>
                    <label className="mb-1 block font-medium text-slate-700">
                      Display Order
                    </label>
                    <input
                      type="number"
                      value={newMeeting.displayOrder}
                      onChange={(e) =>
                        setNewMeeting({
                          ...newMeeting,
                          displayOrder: Number(e.target.value),
                        })
                      }
                      className="w-full rounded border p-2 outline-none focus:border-brand-500"
                    />
                  </div>
                </div>
                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <label className="mb-1 block font-medium text-slate-700">
                      Owner Employee ID
                    </label>
                    <input
                      type="text"
                      value={newMeeting.ownerEmployeeId}
                      onChange={(e) =>
                        setNewMeeting({
                          ...newMeeting,
                          ownerEmployeeId: e.target.value,
                        })
                      }
                      className="w-full rounded border p-2 outline-none focus:border-brand-500"
                    />
                  </div>
                  <div>
                    <label className="mb-1 block font-medium text-slate-700">
                      Linked Task ID
                    </label>
                    <input
                      type="text"
                      value={newMeeting.linkedTaskId}
                      onChange={(e) =>
                        setNewMeeting({
                          ...newMeeting,
                          linkedTaskId: e.target.value,
                        })
                      }
                      className="w-full rounded border p-2 outline-none focus:border-brand-500"
                    />
                  </div>
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Due At
                  </label>
                  <input
                    type="text"
                    value={newMeeting.dueAt}
                    onChange={(e) =>
                      setNewMeeting({ ...newMeeting, dueAt: e.target.value })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Description
                  </label>
                  <textarea
                    rows={2}
                    value={newMeeting.description}
                    onChange={(e) =>
                      setNewMeeting({
                        ...newMeeting,
                        description: e.target.value,
                      })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Content
                  </label>
                  <textarea
                    rows={2}
                    value={newMeeting.content}
                    onChange={(e) =>
                      setNewMeeting({ ...newMeeting, content: e.target.value })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Additional Info
                  </label>
                  <input
                    type="text"
                    value={newMeeting.additionalInfo}
                    onChange={(e) =>
                      setNewMeeting({
                        ...newMeeting,
                        additionalInfo: e.target.value,
                      })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div className="flex justify-end gap-2 pt-2">
                  <button
                    type="button"
                    onClick={() => setShowMeetingModal(false)}
                    className="rounded border px-4 py-2 font-medium text-slate-600 hover:bg-slate-50"
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    className="rounded bg-brand-700 px-4 py-2 font-semibold text-white hover:bg-brand-600"
                  >
                    Save Meeting Details
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}
      </div>
    );

  if (page === "employees")
    return (
      <Panel
        title="Employee Profiles"
        sub="Directory of employee profiles, work numbers, and professional biographies"
        action={
          <button
            type="button"
            onClick={() => setShowEmployeeModal(true)}
            className="text-xs font-semibold text-brand-600"
          >
            New employee
          </button>
        }
      >
        <div className="overflow-x-auto">
          <table className="w-full min-w-[760px]">
            <thead className="table-head">
              <tr>
                <th className="px-5 py-3">ID</th>
                <th>Employee</th>
                <th>Work Number</th>
                <th>Title & Role</th>
                <th>Professional Biography</th>
                <th>Skills</th>
              </tr>
            </thead>
            <tbody>
              {employeeList.map((u) => (
                <tr className="border-b border-slate-100" key={u.id}>
                  <td className="px-5 py-4 font-mono text-xs text-brand-700 font-semibold">
                    {u.id}
                  </td>
                  <td>
                    <p className="font-semibold text-slate-900">{u.name}</p>
                    <p className="text-xs text-slate-400">{u.email}</p>
                  </td>
                  <td className="font-mono text-xs text-slate-700">
                    {u.workNumber}
                  </td>
                  <td className="text-xs text-slate-600">{u.title}</td>
                  <td className="max-w-xs text-xs text-slate-500 leading-relaxed">
                    {u.bio}
                  </td>
                  <td>
                    <div className="flex flex-wrap gap-1">
                      {u.skills.map((s) => (
                        <span
                          key={s.id}
                          className="rounded bg-brand-50 px-2 py-0.5 text-[10px] text-brand-700"
                        >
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
        {showEmployeeModal && (
          <CreateEmployeeModal
            employee={newEmployee}
            setEmployee={setNewEmployee}
            onSubmit={handleAddEmployee}
            onClose={() => setShowEmployeeModal(false)}
          />
        )}
      </Panel>
    );

  if (page === "vendors")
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
            {vendorList.map((v) => (
              <div
                className="rounded-xl border border-slate-200 p-5 shadow-sm"
                key={v.id}
              >
                <div className="flex items-center justify-between">
                  <h3 className="font-bold text-slate-900">{v.name}</h3>
                  <Badge tone={v.status === "Active" ? "teal" : "slate"}>
                    {v.status}
                  </Badge>
                </div>
                <p className="mt-1.5 inline-block rounded bg-brand-50 px-2.5 py-1 text-xs font-semibold text-brand-700">
                  {v.category}
                </p>

                <div className="mt-4 space-y-2 text-xs">
                  <div>
                    <span className="font-semibold text-slate-600">
                      Description:{" "}
                    </span>
                    <p className="mt-0.5 text-slate-500">{v.description}</p>
                  </div>
                  <div>
                    <span className="font-semibold text-slate-600">
                      Notes:{" "}
                    </span>
                    <p className="mt-0.5 text-slate-500">{v.notes}</p>
                  </div>
                </div>

                {(v.contact || v.phone) && (
                  <div className="mt-4 border-t pt-3 text-xs text-slate-400 space-y-0.5">
                    {v.contact && <p>Contact: {v.contact}</p>}
                    {v.phone && <p>Phone: {v.phone}</p>}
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
                <h3 className="text-base font-semibold text-slate-900">
                  Add Vendor
                </h3>
                <button
                  type="button"
                  onClick={() => setShowVendorModal(false)}
                  className="text-slate-400 hover:text-slate-600"
                >
                  Γ£ò
                </button>
              </div>
              <form
                onSubmit={handleAddVendor}
                className="mt-4 space-y-3 text-xs"
              >
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Name
                  </label>
                  <input
                    type="text"
                    required
                    value={newVendor.name}
                    onChange={(e) =>
                      setNewVendor({ ...newVendor, name: e.target.value })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Category
                  </label>
                  <input
                    type="text"
                    required
                    value={newVendor.category}
                    onChange={(e) =>
                      setNewVendor({ ...newVendor, category: e.target.value })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Description
                  </label>
                  <textarea
                    rows={2}
                    value={newVendor.description}
                    onChange={(e) =>
                      setNewVendor({
                        ...newVendor,
                        description: e.target.value,
                      })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Notes
                  </label>
                  <textarea
                    rows={2}
                    value={newVendor.notes}
                    onChange={(e) =>
                      setNewVendor({ ...newVendor, notes: e.target.value })
                    }
                    className="w-full rounded border p-2 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-medium text-slate-700">
                    Status
                  </label>
                  <select
                    value={newVendor.status}
                    onChange={(e) =>
                      setNewVendor({
                        ...newVendor,
                        status: e.target.value as "Active" | "Inactive",
                      })
                    }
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
                  <button
                    type="submit"
                    className="rounded bg-brand-700 px-4 py-2 font-semibold text-white hover:bg-brand-600"
                  >
                    Save Vendor
                  </button>
                </div>
              </form>
            </div>
          </div>
        )}
      </div>
    );

  if (page === "files")
    return (
      <div className="space-y-6">
        <Panel
          title="Files Repository"
          sub="Upload files with a title specification"
        >
          <div className="p-6">
            <form
              onSubmit={handleFileUpload}
              className="mb-6 rounded-xl border border-slate-200 bg-slate-50/50 p-5"
            >
              <h3 className="mb-3 text-sm font-semibold text-slate-800">
                Upload New File
              </h3>
              <div className="grid gap-4 md:grid-cols-[1fr_1fr_auto] items-end">
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-700">
                    File Title
                  </label>
                  <input
                    type="text"
                    required
                    placeholder="Enter file titleΓÇª"
                    value={newFileTitle}
                    onChange={(e) => setNewFileTitle(e.target.value)}
                    className="w-full rounded-lg border border-slate-300 bg-white p-2.5 text-xs text-slate-900 outline-none focus:border-brand-500"
                  />
                </div>
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-700">
                    Choose File
                  </label>
                  <input
                    type="file"
                    required
                    onChange={(e) =>
                      setSelectedFile(e.target.files?.[0] || null)
                    }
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
                  {fileList.map((f) => (
                    <tr key={f.id} className="border-b border-slate-100">
                      <td className="px-5 py-4 font-semibold text-slate-900">
                        {f.title}
                      </td>
                      <td className="text-xs font-mono text-slate-600">
                        {f.fileName}
                      </td>
                      <td className="text-xs text-slate-500">{f.fileSize}</td>
                      <td className="text-xs text-slate-400">{f.uploadedAt}</td>
                      <td>
                        <button
                          type="button"
                          onClick={() =>
                            alert(`Downloading file: ${f.fileName}`)
                          }
                          className="text-xs font-semibold text-brand-600 hover:underline"
                        >
                          Download ≡ƒíç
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

  if (page === "admin-accounts")
    return (
      <div className="space-y-6">
        <Panel
          title="Admin Accounts Management"
          sub="Create admin accounts with email-only input, initial pending status, and verification control"
        >
          <div className="p-6">
            <form
              onSubmit={handleCreateAdminAccount}
              className="mb-6 rounded-xl border border-slate-200 bg-slate-50/50 p-5"
            >
              <h3 className="mb-2 text-sm font-semibold text-slate-800">
                Create New Admin Account
              </h3>
              <p className="mb-4 text-xs text-slate-500">
                Provide ONLY an email address. The account will start in pending
                status.
              </p>
              <div className="flex max-w-md gap-3">
                <input
                  type="email"
                  required
                  placeholder="admin.user@asquare.co"
                  value={adminEmail}
                  onChange={(e) => setAdminEmail(e.target.value)}
                  className="flex-1 rounded-lg border border-slate-300 bg-white p-2.5 text-xs text-slate-900 outline-none focus:border-brand-500"
                />
                <button
                  type="submit"
                  className="rounded-lg bg-brand-700 px-5 py-2.5 text-xs font-semibold text-white transition hover:bg-brand-600"
                >
                  Create Account
                </button>
              </div>
            </form>

            <div className="overflow-x-auto">
              <table className="w-full min-w-[600px]">
                <thead className="table-head">
                  <tr>
                    <th className="px-5 py-3">Account ID</th>
                    <th>Email</th>
                    <th>Status</th>
                    <th>Created At</th>
                    <th>Verification Action</th>
                  </tr>
                </thead>
                <tbody>
                  {adminAccounts.map((acc) => (
                    <tr key={acc.id} className="border-b border-slate-100">
                      <td className="px-5 py-4 font-mono text-xs text-slate-500">
                        {acc.id}
                      </td>
                      <td className="font-semibold text-slate-900">
                        {acc.email}
                      </td>
                      <td>
                        <Badge
                          tone={acc.status === "verified" ? "teal" : "amber"}
                        >
                          {acc.status}
                        </Badge>
                      </td>
                      <td className="text-xs text-slate-400">
                        {acc.createdAt}
                      </td>
                      <td>
                        {acc.status === "pending" ? (
                          <button
                            type="button"
                            onClick={() => handleVerifyAccount(acc.id)}
                            className="rounded-md bg-amber-600 px-3 py-1.5 text-xs font-semibold text-white shadow-sm transition hover:bg-amber-700"
                          >
                            Verify Account
                          </button>
                        ) : (
                          <span className="text-xs font-semibold text-brand-600">
                            Γ£ô Verified
                          </span>
                        )}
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

  if (page === "website-management") return <WebsiteManagement />;

  return (
    <Panel
      title={
        page === "content"
          ? "Website Content"
          : page === "careers"
            ? "Careers & Applications"
            : "Services"
      }
      sub="Workspace module ready for system operations"
    >
      <div className="p-8 text-center">
        <div className="mx-auto grid h-12 w-12 place-items-center rounded-xl bg-brand-50 text-xl text-brand-700">
          Γîÿ
        </div>
        <h3 className="mt-4 font-semibold">Manage Workspace Content</h3>
        <p className="mx-auto mt-2 max-w-md text-sm leading-6 text-slate-500">
          This module is active and connected to the A Square core system.
        </p>
      </div>
    </Panel>
  );
}

function TaskTable({
  rows,
  full = false,
  onCreate,
}: {
  rows: Task[];
  full?: boolean;
  onCreate?: () => void;
}) {
  return (
    <Panel
      title={full ? "Task Management" : "Department Tasks"}
      action={
        onCreate ? (
          <button
            type="button"
            onClick={onCreate}
            className="text-xs font-semibold text-brand-600"
          >
            New task
          </button>
        ) : (
          <button
            type="button"
            className="text-xs font-semibold text-brand-600"
          >
            Filter
          </button>
        )
      }
    >
      <div className="overflow-x-auto">
        <table className="w-full min-w-[720px]">
          <thead className="table-head">
            <tr>
              <th className="px-5 py-3">Task</th>
              <th>Department</th>
              <th>Owner</th>
              <th>Deadline</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((x) => (
              <tr className="border-b border-slate-50 last:border-0" key={x.id}>
                <td className="px-5 py-4">
                  <p className="font-medium">{x.title}</p>
                  <p className="text-xs text-slate-400">
                    {x.id} ┬╖ {x.project}
                  </p>
                </td>
                <td className="text-xs">{x.department.toUpperCase()}</td>
                <td>{x.assignee}</td>
                <td className="text-xs text-slate-500">{x.deadline}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Panel>
  );
}

type TaskDraft = {
  title: string;
  department: Task["department"];
  assignee: string;
  project: string;
  deadline: string;
};
type ProjectDraft = {
  name: string;
  department: Project["department"];
  manager: string;
  deadline: string;
  team: number;
};
type EmployeeDraft = {
  name: string;
  email: string;
  workNumber: string;
  title: string;
  bio: string;
};

function ModalShell({
  title,
  children,
  onClose,
}: {
  title: string;
  children: React.ReactNode;
  onClose: () => void;
}) {
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
      <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-2xl">
        <div className="flex items-center justify-between border-b pb-3">
          <h3 className="text-base font-semibold text-slate-900">{title}</h3>
          <button
            type="button"
            onClick={onClose}
            className="text-slate-400 hover:text-slate-600"
          >
            x
          </button>
        </div>
        {children}
      </div>
    </div>
  );
}

function CreateTaskModal({
  task,
  setTask,
  onSubmit,
  onClose,
}: {
  task: TaskDraft;
  setTask: (task: TaskDraft) => void;
  onSubmit: (event: React.FormEvent) => void;
  onClose: () => void;
}) {
  return (
    <ModalShell title="Create task" onClose={onClose}>
      <form onSubmit={onSubmit} className="mt-4 space-y-3 text-xs">
        <label className="block font-medium text-slate-700">
          Task title
          <input
            required
            value={task.title}
            onChange={(event) =>
              setTask({ ...task, title: event.target.value })
            }
            className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
          />
        </label>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">
            Department
            <select
              value={task.department}
              onChange={(event) =>
                setTask({
                  ...task,
                  department: event.target.value as Task["department"],
                })
              }
              className="mt-1 w-full rounded border p-2"
            >
              <option value="marketing">Marketing</option>
              <option value="it">IT</option>
              <option value="events">Event Planning</option>
            </select>
          </label>
          <label className="font-medium text-slate-700">
            Owner
            <input
              required
              value={task.assignee}
              onChange={(event) =>
                setTask({ ...task, assignee: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">
            Project
            <input
              value={task.project}
              onChange={(event) =>
                setTask({ ...task, project: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
          <label className="font-medium text-slate-700">
            Deadline
            <input
              required
              value={task.deadline}
              onChange={(event) =>
                setTask({ ...task, deadline: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded border px-4 py-2 text-slate-600"
          >
            Cancel
          </button>
          <button
            type="submit"
            className="rounded bg-brand-700 px-4 py-2 font-semibold text-white"
          >
            Create task
          </button>
        </div>
      </form>
    </ModalShell>
  );
}

function CreateProjectModal({
  project,
  setProject,
  onSubmit,
  onClose,
}: {
  project: ProjectDraft;
  setProject: (project: ProjectDraft) => void;
  onSubmit: (event: React.FormEvent) => void;
  onClose: () => void;
}) {
  return (
    <ModalShell title="Create project" onClose={onClose}>
      <form onSubmit={onSubmit} className="mt-4 space-y-3 text-xs">
        <label className="block font-medium text-slate-700">
          Project name
          <input
            required
            value={project.name}
            onChange={(event) =>
              setProject({ ...project, name: event.target.value })
            }
            className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
          />
        </label>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">
            Department
            <select
              value={project.department}
              onChange={(event) =>
                setProject({
                  ...project,
                  department: event.target.value as Project["department"],
                })
              }
              className="mt-1 w-full rounded border p-2"
            >
              <option value="marketing">Marketing</option>
              <option value="it">IT</option>
              <option value="events">Event Planning</option>
            </select>
          </label>
          <label className="font-medium text-slate-700">
            Manager
            <input
              required
              value={project.manager}
              onChange={(event) =>
                setProject({ ...project, manager: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">
            Deadline
            <input
              required
              value={project.deadline}
              onChange={(event) =>
                setProject({ ...project, deadline: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
          <label className="font-medium text-slate-700">
            Team members
            <input
              required
              type="number"
              min="1"
              value={project.team}
              onChange={(event) =>
                setProject({ ...project, team: Number(event.target.value) })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
        </div>
        <div className="flex justify-end gap-2 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded border px-4 py-2 text-slate-600"
          >
            Cancel
          </button>
          <button
            type="submit"
            className="rounded bg-brand-700 px-4 py-2 font-semibold text-white"
          >
            Create project
          </button>
        </div>
      </form>
    </ModalShell>
  );
}

function CreateEmployeeModal({
  employee,
  setEmployee,
  onSubmit,
  onClose,
}: {
  employee: EmployeeDraft;
  setEmployee: (employee: EmployeeDraft) => void;
  onSubmit: (event: React.FormEvent) => void;
  onClose: () => void;
}) {
  return (
    <ModalShell title="Create employee profile" onClose={onClose}>
      <form onSubmit={onSubmit} className="mt-4 space-y-3 text-xs">
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">
            Full name
            <input
              required
              value={employee.name}
              onChange={(event) =>
                setEmployee({ ...employee, name: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
          <label className="font-medium text-slate-700">
            Work number
            <input
              required
              value={employee.workNumber}
              onChange={(event) =>
                setEmployee({ ...employee, workNumber: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <label className="font-medium text-slate-700">
            Email
            <input
              type="email"
              value={employee.email}
              onChange={(event) =>
                setEmployee({ ...employee, email: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
          <label className="font-medium text-slate-700">
            Job title
            <input
              value={employee.title}
              onChange={(event) =>
                setEmployee({ ...employee, title: event.target.value })
              }
              className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
            />
          </label>
        </div>
        <label className="block font-medium text-slate-700">
          Professional biography
          <textarea
            required
            rows={4}
            value={employee.bio}
            onChange={(event) =>
              setEmployee({ ...employee, bio: event.target.value })
            }
            className="mt-1 w-full rounded border p-2 outline-none focus:border-brand-500"
          />
        </label>
        <div className="flex justify-end gap-2 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="rounded border px-4 py-2 text-slate-600"
          >
            Cancel
          </button>
          <button
            type="submit"
            className="rounded bg-brand-700 px-4 py-2 font-semibold text-white"
          >
            Create profile
          </button>
        </div>
      </form>
    </ModalShell>
  );
}
