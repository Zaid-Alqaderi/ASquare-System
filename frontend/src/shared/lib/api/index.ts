export { INTERNAL_API_URL, ACTIVATION_RESEND_MS } from "./internal-api.config";
export {
  InternalApiError,
  listEmployees,
  createEmployee,
  sendActivation,
  getCurrentEmployee,
} from "./internal-api";
export type {
  EmployeeDirectoryItem,
  EmployeeStatus,
  CreateEmployeeInput,
  CreateEmployeeResult,
  CurrentEmployee,
} from "./internal-api";
