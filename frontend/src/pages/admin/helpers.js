import { useCallback, useState } from "react";

// Shared helpers for the admin / question bank pages. Limits mirror backend/Dtos/*.cs.

export const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
export const DIFFICULTIES = ["Easy", "Medium", "Hard"];
export const OPTION_LETTERS = ["A", "B", "C", "D"];

/** Message when the trimmed text length is outside min..max characters, otherwise undefined. */
export function lengthError(label, value, min, max) {
  const length = value.trim().length;
  if (length === 0 && min > 0) {
    return `${label} is required.`;
  }
  if (length < min) {
    return `${label} must be at least ${min} characters.`;
  }
  if (length > max) {
    return `${label} must be at most ${max} characters.`;
  }
  return undefined;
}

export function emailError(value) {
  const email = value.trim();
  if (!email) {
    return "Email is required.";
  }
  return email.length > 256 || !EMAIL_PATTERN.test(email)
    ? "Enter a valid email address."
    : undefined;
}

/** True when any message (or any message inside an array of messages) is set. */
export function hasErrors(errors) {
  return Object.values(errors).flat().some(Boolean);
}

/** withQuery("/users", { role: "Student", search: "" }) → "/users?role=Student" (empty values left out). */
export function withQuery(path, params) {
  const query = new URLSearchParams(
    Object.entries(params).filter(
      ([, value]) => value !== "" && value !== null && value !== undefined,
    ),
  ).toString();
  return query ? `${path}?${query}` : path;
}

/**
 * Busy and error state for a save/delete button.
 * run(asyncAction) resolves to true when the action succeeded; a thrown ApiError ends up in `error`.
 */
export function useAction() {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState(null);

  const run = useCallback(async (action) => {
    setBusy(true);
    setError(null);
    try {
      await action();
      return true;
    } catch (actionError) {
      setError(actionError);
      return false;
    } finally {
      setBusy(false);
    }
  }, []);

  return { run, busy, error };
}
