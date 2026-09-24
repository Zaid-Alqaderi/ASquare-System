"use client";

import Link from "next/link";
import { FORGOT_PASSWORD_ROUTE } from "@/features/auth/config";
import {
  AuthCard,
  FormError,
  FormField,
  PasswordField,
  SubmitButton,
} from "@/shared/components/ui";
import useLogin from "@/features/auth/hooks/useLogin";
import LoginFooter from "./Login.Footer";

export function Login() {
  const { register, handleSubmit, errors, isSubmitting, onSubmit, sessionState } =
    useLogin();

  if (sessionState !== "anonymous") {
    return null;
  }

  return (
    <AuthCard
      title="Login"
      description="Authenticate with your A Square work credentials."
      footer={<LoginFooter />}
    >
      <form className="grid gap-5" onSubmit={handleSubmit(onSubmit)} noValidate>
        <FormError message={errors.root?.message} />

        <FormField
          id="login-email"
          label="Work email"
          type="email"
          autoComplete="username"
          inputMode="email"
          error={errors.email?.message}
          disabled={isSubmitting}
          required
          placeholder="username@a-square.org"
          {...register("email")}
        />

        <PasswordField
          id="login-password"
          label="Password"
          autoComplete="current-password"
          error={errors.password?.message}
          disabled={isSubmitting}
          required
          placeholder="••••••••••••••"
          {...register("password")}
        />

        <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
          <Link
            className="w-fit font-semibold text-asquare-primary no-underline transition-colors duration-200 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-asquare-ring/40"
            href={FORGOT_PASSWORD_ROUTE}
          >
            Forgot password?
          </Link>
          <SubmitButton
            className="md:w-auto md:min-w-[9.5rem]"
            loading={isSubmitting}
            loadingLabel="Signing in…"
          >
            Login
          </SubmitButton>
        </div>
      </form>
    </AuthCard>
  );
}
