Set `NEXT_PUBLIC_INTERNAL_API_URL` to the ASP.NET Host origin (default `http://localhost:8080`) so Employees can create pending accounts, send activation mail, and load the signed-in Identity employee.

Run the app on port **3002** (`npm run dev`) so it does not collide with Human Identity on 3000. Unauthenticated visitors are sent to Human Identity login (`NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL`, default `http://localhost:3000/login`).

After MFA, the Host sets HttpOnly session cookies. This frontend sends those cookies with Host requests (`credentials: "include"`). Access Portal is not in the path yet.
