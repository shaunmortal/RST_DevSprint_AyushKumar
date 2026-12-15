// Small fetch wrapper for the ExamSphere API: adds the JWT, parses JSON and turns
// ASP.NET Core ProblemDetails responses into readable error messages.

const API_URL = (import.meta.env.REACT_APP_API_URL || "http://localhost:5080").replace(/\/+$/, "");
// The JWT lives in sessionStorage: it survives a refresh but not closing the tab, and it is not
// shared between tabs, so each tab can be signed in as a different user.
const TOKEN_KEY = "examsphere.token";

export class ApiError extends Error {
  constructor(status, message, fieldErrors = null) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.fieldErrors = fieldErrors;
  }
}

export function getToken() {
  return sessionStorage.getItem(TOKEN_KEY);
}

export function setToken(token) {
  sessionStorage.setItem(TOKEN_KEY, token);
}

export function clearToken() {
  sessionStorage.removeItem(TOKEN_KEY);
}

let handleUnauthorized = () => {};

/** Called when the server rejects the saved token (expired, user deactivated...). */
export function setUnauthorizedHandler(handler) {
  handleUnauthorized = handler;
}

function problemMessage(problem, status) {
  if (problem?.errors) {
    return Object.values(problem.errors).flat().join(" ");
  }
  return problem?.detail || problem?.title || `Request failed (${status}).`;
}

/**
 * Calls the API. `path` starts after /api, e.g. api("/exams").
 * A Blob body (e.g. a camera clip) is sent as is; other bodies are sent as JSON.
 * With `responseType: "blob"` a successful response is returned as a Blob (e.g. a video).
 * Throws ApiError with a user-friendly message; status 0 means the server could not be reached.
 */
export async function api(path, { method = "GET", body, signal, responseType = "json" } = {}) {
  const token = getToken();
  const isBlob = body instanceof Blob;
  const headers = { Accept: responseType === "blob" ? "*/*" : "application/json" };
  if (body !== undefined) {
    headers["Content-Type"] = isBlob ? body.type : "application/json";
  }
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  let response;
  try {
    response = await fetch(`${API_URL}/api${path}`, {
      method,
      headers,
      body: body === undefined || isBlob ? body : JSON.stringify(body),
      signal,
    });
  } catch (error) {
    if (error.name === "AbortError") {
      throw error;
    }
    throw new ApiError(0, "Cannot reach the server. Check your connection and try again.");
  }

  if (response.status === 204) {
    return null;
  }
  if (response.ok && responseType === "blob") {
    return response.blob();
  }
  const data = await response.json().catch(() => null);
  if (!response.ok) {
    if (response.status === 401 && token) {
      handleUnauthorized();
    }
    throw new ApiError(response.status, problemMessage(data, response.status), data?.errors);
  }
  return data;
}
