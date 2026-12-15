// Mirrors the password rules in backend/Dtos/AuthDtos.cs and UserDtos.cs.
const MIN_LENGTH = 8;
const MAX_LENGTH = 128;

/** Not trimmed: spaces can be part of a password. */
export function passwordError(password) {
  return password.length < MIN_LENGTH || password.length > MAX_LENGTH
    ? `Password must be ${MIN_LENGTH} to ${MAX_LENGTH} characters.`
    : undefined;
}

/** Field errors of the "Change password" form; a field without a problem is undefined. */
export function passwordChangeErrors({ currentPassword, newPassword, repeatedPassword }) {
  const isUnchanged = newPassword !== "" && newPassword === currentPassword;
  return {
    currentPassword: currentPassword ? undefined : "Enter your current password.",
    newPassword: isUnchanged
      ? "The new password must be different from the current one."
      : passwordError(newPassword),
    repeatedPassword:
      repeatedPassword === newPassword ? undefined : "The two new passwords are not the same.",
  };
}
