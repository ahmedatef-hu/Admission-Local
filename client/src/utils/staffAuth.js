import { jwtDecode } from "jwt-decode";

export const STAFF_ROLES = Object.freeze({
  SUPER_ADMIN: "SuperAdmin",
  RECEPTION_COORDINATOR: "ReceptionCoordinator",
  INTERVIEWER: "Interviewer",
  BOARD: "Board",
  STUDENT_AFFAIR: "StudentAffair",
});

export const STAFF_ROLE_ROUTES = Object.freeze({
  [STAFF_ROLES.SUPER_ADMIN]: "/super-admin/dashboard",
  [STAFF_ROLES.RECEPTION_COORDINATOR]:
    "/reception-coordinator/register-student",
  [STAFF_ROLES.INTERVIEWER]: "/admin/dashboard",
  [STAFF_ROLES.BOARD]: "/board-admin/dashboard",
  [STAFF_ROLES.STUDENT_AFFAIR]: "/student-affair/search",
});

const ROLE_CLAIM =
  "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";
const NAME_CLAIM =
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name";
const EMAIL_CLAIM =
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress";
const ID_CLAIM =
  "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier";

export const getStaffRole = (claims = {}) =>
  claims.role || claims.Role || claims[ROLE_CLAIM] || null;

export const canAccessStaffRoles = (sessionRole, allowedRoles) =>
  sessionRole === STAFF_ROLES.SUPER_ADMIN ||
  !allowedRoles ||
  allowedRoles.includes(sessionRole);

export const getStaffSession = (token) => {
  if (!token || typeof token !== "string") {
    throw new Error("No staff authentication token is available.");
  }

  const claims = jwtDecode(token);
  const role = getStaffRole(claims);
  const destination = STAFF_ROLE_ROUTES[role];

  if (!destination) {
    throw new Error(
      role
        ? `The role "${role}" is not authorized for the Admission System.`
        : "No Admission System role was found in the authentication token."
    );
  }

  const expiresAt = Number(claims.exp) * 1000;
  if (Number.isFinite(expiresAt) && Date.now() >= expiresAt) {
    throw new Error("Your staff session has expired. Please sign in again.");
  }

  return {
    token,
    claims,
    role,
    destination,
    expiresAt: Number.isFinite(expiresAt) ? expiresAt : null,
    name:
      claims.FullNameEn ||
      claims.FullNameAr ||
      claims.fullName ||
      claims.FullName ||
      claims.name ||
      claims[NAME_CLAIM] ||
      "",
    email: claims.Email || claims.email || claims[EMAIL_CLAIM] || "",
    userId:
      claims.AccountId || claims.id || claims.sub || claims[ID_CLAIM] || "",
  };
};

const TOKEN_KEY = "staffToken";

export const getStoredStaffToken = () =>
  localStorage.getItem(TOKEN_KEY) ||
  // legacy keys kept for backward compatibility during migration
  localStorage.getItem("adminToken") ||
  localStorage.getItem("receptionCoordinatorToken");

export const storeStaffToken = (token) =>
  localStorage.setItem(TOKEN_KEY, token);

export const clearStoredStaffSession = () => {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem("adminToken");
  localStorage.removeItem("receptionCoordinatorToken");
  localStorage.removeItem("userName");
  localStorage.removeItem("userEmail");
  localStorage.removeItem("userId");
  localStorage.removeItem("userRole");
  sessionStorage.removeItem("cas_401_retry");
  sessionStorage.removeItem("cas_force_login");
};
