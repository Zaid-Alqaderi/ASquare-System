'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useEffect, useMemo, useRef, useState } from 'react';
import { BsFillMoonFill } from 'react-icons/bs';
import { FaFileUpload } from 'react-icons/fa';
import { ImSun } from 'react-icons/im';
import { IoChatbubble } from 'react-icons/io5';
import { Avatar, Badge, Panel } from '@/shared/components/ui';
import { roleLabel } from '@/shared/config';
import { initialChatMessages, meetings, projects, tasks, users, vendors } from '@/shared/data/mock-data';
import { ChatMessage, Skill, User } from '@/shared/types';
import { PageFeature } from '@/features/pages';
import { PageIcon } from '../PageIcon';

const nav = [
  ['OVERVIEW', ['dashboard', 'calendar']],
  ['WORK', ['tasks', 'projects', 'meetings']],
  ['PEOPLE', ['employees']],
  ['MANAGEMENT', ['careers', 'services', 'vendors']],
  ['FILES', ['files']],
  ['WEBSITE', ['content', 'website-management']],
  ['ADMIN', ['admin-accounts']]
] as const;

const labels: Record<string, string> = {
  dashboard: 'Dashboard',
  calendar: 'Calendar',
  tasks: 'Tasks',
  projects: 'Projects',
  meetings: 'Meeting Details',
  employees: 'Employee Profiles',
  careers: 'Careers',
  services: 'Services',
  vendors: 'Vendors',
  'admin-accounts': 'Employment Profiles',
  files: 'Files Repository',
  content: 'Website Content',
  'website-management': 'Website Management'
};

function tone(status: string) {
  if (['Delayed', 'Cancelled'].includes(status)) return 'red';
  if (['Done', 'Completed', 'Paid', 'In Progress', 'Active', 'Upcoming'].includes(status)) return 'teal';
  if (status === 'High') return 'red';
  if (status === 'Medium') return 'amber';
  return 'slate';
}

function Metric({ label, value, delta }: { label: string; value: string; delta: string }) {
  return (
    <div className="card p-5">
      <p className="text-xs font-medium text-slate-500">{label}</p>
      <div className="mt-3 flex items-end justify-between">
        <b className="text-2xl tracking-tight">{value}</b>
        <span className="text-xs text-brand-600">{delta}</span>
      </div>
    </div>
  );
}

export function Workspace({ page }: { page: string }) {
  const router = useRouter();
  const [search, setSearch] = useState('');
  const [open, setOpen] = useState(false);

  const [currentUser, setCurrentUser] = useState<User>(users[0]);
  const [showProfileModal, setShowProfileModal] = useState(false);
  const [newSkillName, setNewSkillName] = useState('');
  const [newDisplayOrder, setNewDisplayOrder] = useState<number>(1);

  const [showChatDrawer, setShowChatDrawer] = useState(false);
  const [chatMessages, setChatMessages] = useState<ChatMessage[]>(initialChatMessages);
  const [chatText, setChatText] = useState('');
  const [chatFile, setChatFile] = useState<File | null>(null);
  const [createRequest, setCreateRequest] = useState(0);

  const sidebarNavRef = useRef<HTMLElement | null>(null);
  const [theme, setTheme] = useState<'light' | 'dark'>(() => {
    if (typeof window === 'undefined') return 'light';
    return window.localStorage.getItem('a-square-theme') === 'dark' ? 'dark' : 'light';
  });

  useEffect(() => {
    document.body.dataset.theme = theme;
    window.localStorage.setItem('a-square-theme', theme);
  }, [theme]);

  useEffect(() => {
    if (!open) return;

    const closeOnEscape = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };

    document.addEventListener('keydown', closeOnEscape);
    return () => document.removeEventListener('keydown', closeOnEscape);
  }, [open]);

  useEffect(() => {
    const savedScrollTop = window.sessionStorage.getItem('a-square-sidebar-scroll');
    if (savedScrollTop === null) return;

    requestAnimationFrame(() => {
      if (sidebarNavRef.current) sidebarNavRef.current.scrollTop = Number(savedScrollTop);
    });
  }, [page]);

  const title = labels[page] || 'Dashboard';
  const all = [
    ...tasks.map(x => ({ type: 'Task', name: x.title, href: '/tasks' })),
    ...projects.map(x => ({ type: 'Project', name: x.name, href: '/projects' })),
    ...users.map(x => ({ type: 'Employee', name: x.name, href: '/employees' })),
    ...meetings.map(x => ({ type: 'Meeting', name: x.title, href: '/meetings' })),
    ...vendors.map(x => ({ type: 'Vendor', name: x.name, href: '/vendors' })),
    ...Object.entries(labels).map(([href, name]) => ({
      type: 'System section',
      name,
      href: `/${href}`
    }))
  ];

  const results = useMemo(
    () => (search.length > 1 ? all.filter(x => x.name.toLowerCase().includes(search.toLowerCase())).slice(0, 6) : []),
    [search]
  );

  const handleAddSkill = (e: React.FormEvent) => {
    e.preventDefault();
    if (!newSkillName.trim()) return;

    const newSkill: Skill = {
      id: 's-' + (currentUser.skills.length + 1),
      skillName: newSkillName.trim(),
      displayOrder: Number(newDisplayOrder) || 1
    };

    setCurrentUser(prev => ({
      ...prev,
      skills: [...prev.skills, newSkill]
    }));
    setNewSkillName('');
    setNewDisplayOrder(currentUser.skills.length + 2);
  };

  const handleSendChatMessage = (e: React.FormEvent) => {
    e.preventDefault();
    if (!chatText.trim() && !chatFile) return;

    const newMessage: ChatMessage = {
      id: 'msg-' + (chatMessages.length + 1),
      sender: currentUser.name,
      text: chatText.trim(),
      attachedFile: chatFile
        ? {
            name: chatFile.name,
            size: (chatFile.size / (1024 * 1024)).toFixed(2) + ' MB'
          }
        : undefined,
      timestamp: new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })
    };

    setChatMessages(prev => [...prev, newMessage]);
    setChatText('');
    setChatFile(null);
  };

  return (
    <div className={theme === 'dark' ? 'min-h-screen bg-slate-950 text-slate-100' : 'min-h-screen bg-sand text-slate-900'}>
      {open && <button type="button" aria-label="Close navigation" onClick={() => setOpen(false)} className="fixed inset-0 z-30 bg-slate-900/40 md:hidden" />}
      <aside className={'fixed inset-y-0 left-0 z-40 flex w-[min(16rem,calc(100vw-1rem))] flex-col border-r border-slate-200 bg-white p-4 shadow-xl transition-transform duration-200 md:z-30 md:w-64 md:translate-x-0 md:shadow-none ' + (open ? 'translate-x-0' : '-translate-x-full md:translate-x-0')}>
        <Link href="/" aria-label="Go to dashboard" className="mb-8 flex items-center gap-3 px-2">
          <img src="/logo.svg" alt="A Square logo" className="h-9 w-9 rounded-lg object-cover" />
          <div>
            <b className="text-sm tracking-wide">A SQUARE</b>
            <p className="text-[10px] tracking-widest text-slate-400">INTERNAL SYSTEM</p>
          </div>
        </Link>
        <nav ref={sidebarNavRef} className="min-h-0 flex-1 space-y-5 overflow-y-auto pb-24">
          {nav.map(([section, items]) => (
            <div key={section}>
              <p className="mb-1 px-3 text-[11px] font-semibold tracking-wider text-slate-700">{section}</p>
              {items.map(item => (
                <Link
                  key={item}
                  href={'/' + item}
                  onClick={event => {
                    event.preventDefault();
                    window.sessionStorage.setItem('a-square-sidebar-scroll', String(sidebarNavRef.current?.scrollTop ?? 0));
                    setOpen(false);
                    router.push('/' + item);
                  }}
                  className={'nav-link ' + (page === item ? 'active' : '')}
                >
                  <span className="flex h-5 w-5 shrink-0 items-center justify-center text-lg text-brand-700">
                    <PageIcon page={item} />
                  </span>
                  {labels[item]}
                  {(item === 'admin-accounts' || item === 'website-management') && (
                    <span className="ml-auto rounded bg-amber-50 px-1.5 py-0.5 text-[9px] font-semibold text-amber-700">ADMIN</span>
                  )}
                </Link>
              ))}
            </div>
          ))}
        </nav>
        <div className="absolute bottom-5 left-4 right-4 border-t bg-white pt-4">
          <div className="flex items-center gap-2 cursor-pointer" onClick={() => setShowProfileModal(true)}>
            <Avatar name={currentUser.name} initials={currentUser.initials} />
            <div className="min-w-0">
              <p className="truncate text-xs font-semibold">{currentUser.name}</p>
              <p className="truncate text-[10px] text-slate-400">
                {roleLabel[currentUser.role]} · {currentUser.workNumber}
              </p>
            </div>
          </div>
        </div>
      </aside>

      <main className="md:ml-64">
        <header className="sticky top-0 z-20 flex min-h-16 flex-wrap items-center gap-3 border-b border-slate-200 bg-white/95 px-4 py-3 backdrop-blur md:h-16 md:flex-nowrap md:gap-4 md:px-8 md:py-0">
          <button type="button" onClick={() => setOpen(!open)} aria-label={open ? 'Close navigation' : 'Open navigation'} className="inline-flex h-10 w-10 shrink-0 items-center justify-center rounded-lg border border-slate-200 bg-slate-50 text-lg text-slate-700 md:hidden">
            ☰
          </button>
          <div className="relative order-3 basis-full md:order-none md:max-w-md md:flex-1">
            <input
              aria-label="Global search"
              value={search}
              onChange={e => setSearch(e.target.value)}
              className="w-full rounded-lg border border-transparent bg-slate-100 py-2 pl-9 pr-3 text-sm outline-none transition-all duration-200 hover:-translate-y-px hover:border-brand-400 hover:bg-white hover:shadow-md focus:border-brand-300 focus:ring-2 focus:ring-brand-100"
              placeholder="Search everything…"
            />
            <span className="absolute left-3 top-2 text-slate-400">⌕</span>
            {search.length > 1 && (
              <div className="absolute top-11 w-full overflow-hidden rounded-lg border border-slate-200 bg-white shadow-lg">
                {results.length > 0 ? (
                  results.map(x => (
                    <button
                      type="button"
                      key={x.type + x.name}
                      onClick={() => {
                        setSearch('');
                        router.push(x.href);
                      }}
                      className="flex w-full items-center justify-between px-3 py-2.5 text-left transition hover:bg-slate-50"
                    >
                      <span>{x.name}</span>
                      <span className="text-xs text-slate-400">{x.type}</span>
                    </button>
                  ))
                ) : (
                  <p className="px-3 py-3 text-sm text-slate-500">No system results found.</p>
                )}
              </div>
            )}
          </div>

          <div className="ml-auto flex shrink-0 items-center gap-2 sm:gap-3">
            <button
              type="button"
              onClick={() => setTheme(theme === 'light' ? 'dark' : 'light')}
              className="flex h-9 w-9 items-center justify-center rounded-full bg-slate-100 text-lg text-brand-700 transition hover:bg-slate-200"
              aria-label={theme === 'light' ? 'Switch to dark mode' : 'Switch to light mode'}
              title={theme === 'light' ? 'Dark mode' : 'Light mode'}
            >
              {theme === 'light' ? <BsFillMoonFill aria-hidden="true" /> : <ImSun aria-hidden="true" />}
            </button>

            {/* Header Chat Icon Button */}
            <button
              type="button"
              onClick={() => setShowChatDrawer(true)}
              className="relative flex h-9 w-9 items-center justify-center rounded-full bg-brand-50 text-brand-700 transition hover:bg-brand-100"
              title="Open chats and file sharing"
            >
              <IoChatbubble aria-hidden="true" />
              <span className="absolute -right-0.5 -top-0.5 flex h-4 w-4 items-center justify-center rounded-full bg-brand-700 text-[9px] font-bold text-white">
                {chatMessages.length}
              </span>
            </button>

            {/* Top-Right Profile Avatar */}
            <button
              type="button"
              onClick={() => setShowProfileModal(true)}
              className="rounded-full transition ring-2 ring-transparent hover:ring-brand-500"
              title="Click to view Profile Skills"
            >
              <Avatar name={currentUser.name} initials={currentUser.initials} />
            </button>
          </div>
        </header>

        <div className="mx-auto min-w-0 max-w-[1550px] p-4 md:p-8">
          <div className="mb-7 flex flex-wrap items-end justify-between gap-3">
            <div>
              <div className="mb-2 text-xs font-medium text-slate-400">A SQUARE / {title.toUpperCase()}</div>
              <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
            </div>
            {['tasks', 'projects', 'meetings'].includes(page) && (
              <button
                type="button"
                onClick={() => {
                  if (page === 'tasks' || page === 'projects' || page === 'employees') setCreateRequest(request => request + 1);
                  else if (page === 'meetings') router.push('/calendar?create=1');
                }}
                className="rounded-lg bg-brand-700 px-4 py-2.5 text-sm font-semibold text-white hover:bg-brand-600"
              >
                + {page === 'tasks' ? 'New task' : page === 'projects' ? 'New project' : page === 'meetings' ? 'New meeting' : 'Create new'}
              </button>
            )}
          </div>

          {page === 'dashboard' ? <Dashboard /> : <PageFeature page={page} createRequest={createRequest} />}
        </div>
      </main>

      {/* Top-Right Profile Skills Modal */}
      {showProfileModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4 backdrop-blur-sm">
          <div className="w-full max-w-lg rounded-xl bg-white p-6 shadow-2xl">
            <div className="flex items-center justify-between border-b pb-3">
              <div className="flex items-center gap-3">
                <Avatar name={currentUser.name} initials={currentUser.initials} />
                <div>
                  <h3 className="text-base font-bold text-slate-900">{currentUser.name} Profile</h3>
                  <p className="text-xs text-slate-500">
                    {currentUser.title} · {currentUser.workNumber}
                  </p>
                </div>
              </div>
              <button type="button" onClick={() => setShowProfileModal(false)} className="text-slate-400 hover:text-slate-600">
                ✕
              </button>
            </div>

            <div className="mt-4 space-y-4 text-xs">
              <div className="rounded-lg bg-slate-50 p-3">
                <span className="font-semibold text-slate-600">Professional Bio:</span>
                <p className="mt-1 text-slate-700">{currentUser.bio}</p>
              </div>

              <div>
                <h4 className="mb-2 text-xs font-bold uppercase tracking-wider text-slate-500">User Skills & Display Order</h4>
                <div className="overflow-hidden rounded-lg border border-slate-200">
                  <table className="w-full text-left">
                    <thead className="bg-slate-100 text-[11px] font-semibold text-slate-600">
                      <tr>
                        <th className="p-2.5">Skill Name</th>
                        <th className="p-2.5">Display Order</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100">
                      {currentUser.skills.map(s => (
                        <tr key={s.id}>
                          <td className="p-2.5 font-medium text-slate-800">{s.skillName}</td>
                          <td className="p-2.5 font-mono text-brand-700 font-bold">#{s.displayOrder}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>

              <form onSubmit={handleAddSkill} className="rounded-lg border border-brand-100 bg-brand-50/50 p-3.5 space-y-3">
                <h5 className="font-semibold text-brand-900">+ Add Skill to Profile</h5>
                <div className="grid grid-cols-[1fr_120px] gap-2">
                  <div>
                    <label className="mb-1 block font-medium text-slate-700">Skill Name</label>
                    <input
                      type="text"
                      required
                      placeholder="e.g. React & Next.js"
                      value={newSkillName}
                      onChange={e => setNewSkillName(e.target.value)}
                      className="w-full rounded border border-slate-300 bg-white p-2 text-slate-900 outline-none focus:border-brand-500"
                    />
                  </div>
                  <div>
                    <label className="mb-1 block font-medium text-slate-700">Display Order</label>
                    <input
                      type="number"
                      required
                      min={1}
                      value={newDisplayOrder}
                      onChange={e => setNewDisplayOrder(Number(e.target.value))}
                      className="w-full rounded border border-slate-300 bg-white p-2 text-slate-900 outline-none focus:border-brand-500"
                    />
                  </div>
                </div>
                <button type="submit" className="w-full rounded bg-brand-700 py-2 font-semibold text-white hover:bg-brand-600">
                  Add Skill
                </button>
              </form>
            </div>
          </div>
        </div>
      )}

      {/* Header Chats & File Sharing Drawer */}
      {showChatDrawer && (
        <div className="fixed inset-0 z-50 flex justify-end bg-slate-900/50 backdrop-blur-sm">
          <div className="flex h-full w-full max-w-md flex-col bg-white shadow-2xl">
            <div className="flex items-center justify-between border-b p-4 bg-brand-700 text-white">
              <div className="flex items-center gap-2">
                <IoChatbubble aria-hidden="true" className="text-lg" />
                <div>
                  <h3 className="text-sm font-bold">Team Chats & File Sharing</h3>
                  <p className="text-[10px] text-brand-200">Send messages and attach files</p>
                </div>
              </div>
              <button type="button" onClick={() => setShowChatDrawer(false)} className="text-white/80 hover:text-white">
                ✕
              </button>
            </div>

            <div className="flex-1 overflow-y-auto p-4 space-y-3">
              {chatMessages.map(msg => (
                <div key={msg.id} className={`flex flex-col ${msg.sender === currentUser.name ? 'items-end' : 'items-start'}`}>
                  <span className="mb-1 text-[10px] text-slate-400">{msg.sender} · {msg.timestamp}</span>
                  <div
                    className={`max-w-[85%] rounded-2xl p-3 text-xs ${
                      msg.sender === currentUser.name ? 'bg-brand-700 text-white rounded-br-none' : 'bg-slate-100 text-slate-800 rounded-bl-none'
                    }`}
                  >
                    {msg.text && <p className="leading-relaxed">{msg.text}</p>}
                    {msg.attachedFile && (
                      <div
                        className={`mt-2 flex items-center gap-2 rounded-lg p-2 text-[11px] ${
                          msg.sender === currentUser.name ? 'bg-brand-800 text-brand-100' : 'bg-slate-200 text-slate-800'
                        }`}
                      >
                        <span>📎</span>
                        <div className="min-w-0 flex-1 truncate">
                          <p className="font-semibold truncate">{msg.attachedFile.name}</p>
                          <p className="text-[9px] opacity-75">{msg.attachedFile.size}</p>
                        </div>
                      </div>
                    )}
                  </div>
                </div>
              ))}
            </div>

            <form onSubmit={handleSendChatMessage} className="border-t p-3 bg-slate-50 space-y-2 text-xs">
              {chatFile && (
                <div className="flex items-center justify-between rounded bg-brand-50 px-3 py-1.5 text-[11px] text-brand-700">
                  <span className="truncate">📎 Attached: {chatFile.name}</span>
                  <button type="button" onClick={() => setChatFile(null)} className="text-red-500 font-bold">
                    ✕
                  </button>
                </div>
              )}
              <div className="flex items-center gap-2">
                <label className="flex h-9 w-9 shrink-0 cursor-pointer items-center justify-center rounded-full bg-slate-200 text-slate-600 hover:bg-slate-300" title="Attach file">
                  <FaFileUpload aria-hidden="true" />
                  <input type="file" className="hidden" onChange={e => setChatFile(e.target.files?.[0] || null)} />
                </label>
                <input
                  type="text"
                  placeholder="Type a message…"
                  value={chatText}
                  onChange={e => setChatText(e.target.value)}
                  className="flex-1 rounded-full border border-slate-300 bg-white px-4 py-2 text-slate-900 outline-none focus:border-brand-500"
                />
                <button type="submit" className="rounded-full bg-brand-700 px-4 py-2 font-semibold text-white hover:bg-brand-600">
                  Send
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

function Dashboard() {
  const router = useRouter();

  return (
    <div className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Metric label="Active projects" value="24" delta="+3 this month" />
        <Metric label="Pending tasks" value="42" delta="8 due today" />
        <Metric label="Completed tasks" value="186" delta="+12% vs Aug" />
        <Metric label="Active vendors" value="3" delta="All available" />
      </div>

      <div className="grid gap-6 xl:grid-cols-[1.45fr_1fr]">
        <Panel
          title={
            <span className="flex items-center gap-2">
              <PageIcon page="tasks" className="text-lg" />
              Tasks needing attention
            </span>
          }
          action={
            <button type="button" onClick={() => router.push('/tasks')} className="text-xs font-semibold text-brand-600">
              View all →
            </button>
          }
        >
          <div className="overflow-x-auto">
            <table className="w-full min-w-[620px]">
              <thead className="table-head">
                <tr>
                  <th className="px-5 py-3">Task</th>
                  <th>Owner</th>
                  <th>Due</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {tasks.slice(0, 4).map(t => (
                  <tr key={t.id} className="border-b border-slate-50 last:border-0">
                    <td className="px-5 py-3">
                      <p className="font-medium">{t.title}</p>
                      <p className="mt-1 text-xs text-slate-400">{t.project}</p>
                    </td>
                    <td className="text-slate-600">{t.assignee}</td>
                    <td className="text-xs text-slate-500">{t.deadline}</td>
                    <td>
                      <Badge tone={tone(t.status) as never}>{t.status}</Badge>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Panel>

        <Panel
          title={
            <span className="flex items-center gap-2">
              <PageIcon page="meetings" className="text-lg" />
              Upcoming meetings
            </span>
          }
          action={
            <button type="button" onClick={() => router.push('/calendar')} className="flex items-center gap-1 text-xs font-semibold text-brand-600">
              <PageIcon page="calendar" />
              Calendar →
            </button>
          }
        >
          <div className="divide-y divide-slate-100 px-5">
            {meetings.slice(0, 3).map(m => (
              <div key={m.id} className="flex gap-3 py-4">
                <div className="w-10 rounded-lg bg-brand-50 pt-1 text-center text-xs font-semibold text-brand-700">
                  <div className="text-[10px]">SEP</div>
                  <div className="text-base">{m.date === 'Today' ? '01' : '03'}</div>
                </div>
                <div>
                  <p className="font-medium">{m.title}</p>
                  <p className="mt-1 text-xs text-slate-400">
                    {m.time} · {m.type}
                  </p>
                </div>
              </div>
            ))}
          </div>
        </Panel>
      </div>
    </div>
  );
}
