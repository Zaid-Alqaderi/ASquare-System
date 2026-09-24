import type { EmployeeStatus } from "./employees.types";

export interface CurrentEmployee {
  employeeId: string;
  email: string;
  firstName: string;
  lastName: string;
  status: EmployeeStatus;
}

export interface EstablishBrowserSessionInput {
  accessToken: string;
  refreshToken: string;
}
