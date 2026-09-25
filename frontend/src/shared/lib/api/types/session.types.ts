import type { EmploymentStatus } from "./employment.types";

export interface CurrentEmployee {
  employeeId: string;
  email: string;
  firstName: string;
  lastName: string;
  status: EmploymentStatus;
}

export interface EstablishBrowserSessionInput {
  accessToken: string;
  refreshToken: string;
}
