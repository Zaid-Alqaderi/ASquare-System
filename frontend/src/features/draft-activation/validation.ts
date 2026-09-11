import { z } from "zod";

const WORK_EMAIL = /^[^\s@]+@a-square\.org$/i;
const PERSON_NAME = new RegExp(
  String.raw`^[\p{L}\p{M}]+(?:[ '\-][\p{L}\p{M}]+)*$`,
  "u",
);

export const WORK_EMAIL_MESSAGE =
  "Email must be a valid @a-square.org work address.";
export const PERSON_NAME_MESSAGE =
  "First and last name must be 1–100 characters and contain only letters, spaces, hyphens, or apostrophes.";

const personName = z
  .string()
  .trim()
  .min(1, PERSON_NAME_MESSAGE)
  .max(100, PERSON_NAME_MESSAGE)
  .regex(PERSON_NAME, PERSON_NAME_MESSAGE);

export const createEmployeeSchema = z.object({
  firstName: personName,
  lastName: personName,
  email: z.string().trim().min(1, WORK_EMAIL_MESSAGE).regex(WORK_EMAIL, WORK_EMAIL_MESSAGE),
  departmentId: z.union([z.literal(""), z.string().uuid()]),
});

export type CreateEmployeeForm = z.infer<typeof createEmployeeSchema>;
