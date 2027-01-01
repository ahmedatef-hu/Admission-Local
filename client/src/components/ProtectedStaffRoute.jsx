import { Link, Navigate, useLocation } from "react-router-dom";
import { useAuth } from "../context/AuthContext";
import {
  canAccessStaffRoles,
  STAFF_ROLES,
} from "../utils/staffAuth";

const SUPER_ADMIN_WORKSPACES = [
  ["SuperAdmin", "/super-admin/dashboard"],
  ["Interviewer", "/admin/dashboard"],
  ["Board", "/board-admin/dashboard"],
  ["Reception", "/reception-coordinator/register-student"],
  ["Student Affair", "/student-affair/search"],
];

const ProtectedStaffRoute = ({ allowedRoles, children }) => {
  const location = useLocation();
  const { isAuthReady, isStaffAuthenticated, staffSession } = useAuth();

  if (!isAuthReady) {
    return (
      <div className="min-h-screen flex items-center justify-center bg-gray-50">
        <div className="h-10 w-10 rounded-full border-4 border-[#ef3131] border-t-transparent animate-spin" />
      </div>
    );
  }

  if (!isStaffAuthenticated || !staffSession) {
    return (
      <Navigate
        to="/admin/login"
        replace
        state={{ returnTo: `${location.pathname}${location.search}` }}
      />
    );
  }

  if (!canAccessStaffRoles(staffSession.role, allowedRoles)) {
    return <Navigate to={staffSession.destination} replace />;
  }

  const isSuperAdmin = staffSession.role === STAFF_ROLES.SUPER_ADMIN;

  return (
    <>
      {isSuperAdmin && (
        <nav
          aria-label="SuperAdmin workspace access"
          className="bg-gray-950 text-white px-4 py-2 overflow-x-auto"
        >
          <div className="max-w-7xl mx-auto flex items-center gap-2 min-w-max">
            <span className="text-xs font-bold uppercase tracking-wide text-red-300 mr-2">
              SuperAdmin Access
            </span>
            {SUPER_ADMIN_WORKSPACES.map(([label, path]) => (
              <Link
                key={path}
                to={path}
                className={`rounded-md px-3 py-1.5 text-xs font-medium transition-colors ${
                  location.pathname === path
                    ? "bg-[#ef3131] text-white"
                    : "bg-white/10 hover:bg-white/20"
                }`}
              >
                {label}
              </Link>
            ))}
          </div>
        </nav>
      )}
      {children}
    </>
  );
};

export default ProtectedStaffRoute;
