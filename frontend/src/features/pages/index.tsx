'use client';

import { AdminAccountsPage } from './admin-accounts/AdminAccountsPage';
import { CalendarPage } from './calendar/CalendarPage';
import { CareersPage } from './careers/CareersPage';
import { ContentPage } from './content/ContentPage';
import { EmployeesPage } from './employees/EmployeesPage';
import { FilesPage } from './files/FilesPage';
import { MeetingsPage } from './meetings/MeetingsPage';
import { ProjectsPage } from './projects/ProjectsPage';
import { ServiceRequestPage } from './service-request/ServiceRequestPage';
import { ServicesPage } from './services/ServicesPage';
import { TasksPage } from './tasks/TasksPage';
import { VendorsPage } from './vendors/VendorsPage';
import { WebsiteManagementPage } from './website-management/WebsiteManagementPage';
import type { PageFeatureProps } from './types';

export function PageFeature({ page, createRequest = 0 }: PageFeatureProps & { page: string }) {
  const props = { createRequest };

  switch (page) {
    case 'calendar':
      return <CalendarPage {...props} />;
    case 'tasks':
      return <TasksPage {...props} />;
    case 'projects':
      return <ProjectsPage {...props} />;
    case 'meetings':
      return <MeetingsPage {...props} />;
    case 'employees':
      return <EmployeesPage {...props} />;
    case 'careers':
      return <CareersPage {...props} />;
    case 'services':
      return <ServicesPage {...props} />;
    case 'vendors':
      return <VendorsPage {...props} />;
    case 'files':
      return <FilesPage {...props} />;
    case 'content':
      return <ContentPage {...props} />;
    case 'website-management':
      return <WebsiteManagementPage {...props} />;
    case 'admin-accounts':
      return <AdminAccountsPage {...props} />;
    case 'service-request':
      return <ServiceRequestPage {...props} />;
    default:
      return null;
  }
}