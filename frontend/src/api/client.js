// Small fetch wrapper for the Invigilo API: adds the JWT, parses JSON, downloads files and
// turns ASP.NET Core ProblemDetails responses into readable error messages.

export const API_URL = (import.meta.env.REACT_APP_API_URL || "http://localhost:5080").replace(
  /\/+$/,
  "",
);
// The JWT lives in sessionStorage: it survives a refresh but not closing the tab, and it is not
// shared between tabs, so each tab can be signed in as a different user.
const TOKEN_KEY = "invigilo.token";

export class ApiError extends Error {
  /** `problem` is the ProblemDetails body of the response, if there was one. */
  constructor(status, message, problem = null) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.problem = problem;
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

/** withQuery("/users", { role: "Student", search: "" }) → "/users?role=Student" (empty values left out). */
export function withQuery(path, params) {
  const query = new URLSearchParams(
    Object.entries(params).filter(
      ([, value]) => value !== "" && value !== null && value !== undefined,
    ),
  ).toString();
  return query ? `${path}?${query}` : path;
}

function problemMessage(problem, status) {
  if (problem?.errors) {
    return Object.values(problem.errors).flat().join(" ");
  }
  return problem?.detail || problem?.title || `Request failed (${status}).`;
}

/**
 * Sends a request with the JWT. A FormData body is sent as multipart/form-data, a Blob (e.g. a camera clip) as is
 * with its own type, anything else as JSON. Returns the response, or throws ApiError if the request failed.
 */
async function send(path, { method = "GET", body, signal, accept = "application/json" } = {}) {
  const token = getToken();
  const headers = { Accept: accept };
  const isRaw = body instanceof FormData || body instanceof Blob;
  if (body !== undefined && !(body instanceof FormData)) {
    headers["Content-Type"] = body instanceof Blob ? body.type : "application/json";
  }
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  let response;
  try {
    response = await fetch(`${API_URL}/api${path}`, {
      method,
      headers,
      body: body === undefined || isRaw ? body : JSON.stringify(body),
      signal,
    });
  } catch (error) {
    if (error.name === "AbortError") {
      throw error;
    }
    throw new ApiError(0, "Cannot reach the server. Check your connection and try again.");
  }

  if (!response.ok) {
    const data = await response.json().catch(() => null);
    if (response.status === 401 && token) {
      handleUnauthorized();
    }
    throw new ApiError(response.status, problemMessage(data, response.status), data);
  }
  return response;
}

/**
 * Calls the API. `path` starts after /api, e.g. api("/exams").
 * With `responseType: "blob"` a successful response is returned as a Blob (e.g. a video).
 * Throws ApiError with a user-friendly message; status 0 means the server could not be reached.
 */
export async function api(path, { responseType = "json", ...options } = {}) {
  const accept = responseType === "blob" ? "*/*" : "application/json";
  const response = await send(path, { ...options, accept });
  if (response.status === 204) {
    return null;
  }
  return responseType === "blob" ? response.blob() : response.json().catch(() => null);
}

/** Loads a page of a list: `path` has the page parameter. `total` counts the rows of all pages. */
export async function apiPage(path, options) {
  const response = await send(path, options);
  return {
    items: await response.json(),
    total: Number(response.headers.get("X-Total-Count")),
  };
}

/** `attachment; filename=a.csv; filename*=UTF-8''a.csv` → "a.csv" (the encoded name wins). */
function fileNameFrom(disposition) {
  const encoded = /filename\*=UTF-8''([^;]+)/i.exec(disposition ?? "");
  if (encoded) {
    return decodeURIComponent(encoded[1]);
  }
  const plain = /filename="?([^";]+)"?/i.exec(disposition ?? "");
  return plain ? plain[1] : "download";
}

/** Downloads a file from the API and saves it under the name the server gives in Content-Disposition. */
export async function download(path) {
  const response = await send(path);
  const url = URL.createObjectURL(await response.blob());
  const link = document.createElement("a");
  link.href = url;
  link.download = fileNameFrom(response.headers.get("Content-Disposition"));
  document.body.append(link);
  link.click();
  link.remove();
  // Revoked once the click has been handled, so the browser can still read the file.
  setTimeout(() => URL.revokeObjectURL(url));
}
