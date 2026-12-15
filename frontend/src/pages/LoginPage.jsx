import { useState } from "react";
import { Navigate, useLocation, useNavigate } from "react-router";

import { homePathFor, useAuth } from "../auth/authContext.js";
import { ErrorAlert } from "../components/ui.jsx";

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const IS_DEVELOPMENT = import.meta.env.REACT_APP_ENV === "development";

// Seeded demo accounts (development data only, see backend/Data/DbSeeder.cs). Not shown in production.
const DEMO_ACCOUNTS = [
  ["Admin", "admin@examsphere.test", "Admin@123"],
  ["Examiner", "examiner@examsphere.test", "Examiner@123"],
  ["Student", "student1@examsphere.test", "Student@123"],
];

function validate(email, password) {
  const errors = {};
  if (!EMAIL_PATTERN.test(email.trim())) {
    errors.email = "Enter a valid email address.";
  }
  if (!password) {
    errors.password = "Enter your password.";
  }
  return errors;
}

function Field({ id, label, error, ...inputProps }) {
  return (
    <div className="field">
      <label htmlFor={id}>{label}</label>
      <input
        id={id}
        aria-invalid={Boolean(error)}
        aria-describedby={error ? `${id}-error` : undefined}
        {...inputProps}
      />
      {error && (
        <span id={`${id}-error`} className="field-error">
          {error}
        </span>
      )}
    </div>
  );
}

export default function LoginPage() {
  const { user, login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [fieldErrors, setFieldErrors] = useState({});
  const [error, setError] = useState(null);
  const [submitting, setSubmitting] = useState(false);

  if (user) {
    return <Navigate to={homePathFor(user.role)} replace />;
  }

  async function handleSubmit(event) {
    event.preventDefault();
    const errors = validate(email, password);
    setFieldErrors(errors);
    if (Object.keys(errors).length > 0) {
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      const loggedIn = await login(email.trim(), password);
      navigate(location.state?.from ?? homePathFor(loggedIn.role), { replace: true });
    } catch (loginError) {
      setError(loginError);
      setSubmitting(false);
    }
  }

  function fillDemo(demoEmail, demoPassword) {
    setEmail(demoEmail);
    setPassword(demoPassword);
    setFieldErrors({});
  }

  return (
    <div className="auth-page">
      <div className="card auth-card">
        <div className="brand">
          <span className="brand-mark" aria-hidden="true">
            ES
          </span>
          ExamSphere
        </div>
        <h1>Sign in</h1>
        <p className="muted">Online Examination &amp; Monitoring System</p>

        <ErrorAlert error={error} />
        <form className="form" onSubmit={handleSubmit} noValidate>
          <Field
            id="email"
            label="Email"
            type="email"
            autoComplete="username"
            value={email}
            onChange={(event) => setEmail(event.target.value)}
            error={fieldErrors.email}
          />
          <Field
            id="password"
            label="Password"
            type="password"
            autoComplete="current-password"
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            error={fieldErrors.password}
          />
          <button type="submit" className="btn btn-primary" disabled={submitting}>
            {submitting ? "Signing in..." : "Sign in"}
          </button>
        </form>

        {IS_DEVELOPMENT && (
          <div className="demo-accounts">
            <p className="muted">Demo accounts (development only, click to fill):</p>
            <table>
              <tbody>
                {DEMO_ACCOUNTS.map(([role, demoEmail, demoPassword]) => (
                  <tr key={role}>
                    <td>
                      <button
                        type="button"
                        className="btn btn-ghost btn-sm"
                        onClick={() => fillDemo(demoEmail, demoPassword)}
                      >
                        {role}
                      </button>
                    </td>
                    <td className="muted">{demoEmail}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </div>
  );
}
