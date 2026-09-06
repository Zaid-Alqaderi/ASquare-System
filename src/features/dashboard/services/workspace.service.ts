import { expenses, meetings, projects, tasks, users, vendors } from '../data/workspace.data';

export const workspaceService = {
  getTasks: async () => tasks,
  getProjects: async () => projects,
  getMeetings: async () => meetings,
  getUsers: async () => users,
  getVendors: async () => vendors,
  getExpenses: async () => expenses,
};
