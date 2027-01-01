"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
} from "react";
import { authAPI } from "../utils/api";
import {
  clearStoredStaffSession,
  getStoredStaffToken,
  STAFF_ROLES,
  STAFF_ROLE_ROUTES,
} from "../utils/staffAuth";

const AuthContext = createContext(null);

const normalizeSession = (data) => {
  const destination = STAFF_ROLE_ROUTES[data?.role];
  if (!destination) throw new Error("The server returned an unauthorized staff role.");

  const expirationSeconds = Number(data.expiresAt);
  return {
    role: data.role,
    name: data.name || "",
    email: data.email || "",
    userId: data.userId || "",
    destination,
    expiresAt: Number.isFinite(expirationSeconds)
      ? expirationSeconds * 1000
      : null,
  };
};

export const useAuth = () => {
  const context = useContext(AuthContext);
  if (!context) throw new Error("useAuth must be used within an AuthProvider");
  return context;
};

export const AuthProvider = ({ children }) => {
  const [staffSession, setStaffSession] = useState(null);
  const [isAuthReady, setIsAuthReady] = useState(false);

  const loginAdmin = useCallback((sessionData) => {
    const nextSession = normalizeSession(sessionData);
    setStaffSession(nextSession);
    setIsAuthReady(true);
    return nextSession;
  }, []);

  const logoutAdmin = useCallback(() => {
    setStaffSession(null);
    clearStoredStaffSession();
    void authAPI.logout().catch(() => undefined);
  }, []);

  // On mount: try to restore session from stored token
  useEffect(() => {
    const storedToken = getStoredStaffToken();

    if (!storedToken) {
      setIsAuthReady(true);
      return;
    }

    let cancelled = false;
    authAPI
      .getSession(storedToken)
      .then((response) => {
        if (!cancelled) setStaffSession(normalizeSession(response.data));
      })
      .catch(() => {
        if (!cancelled) {
          clearStoredStaffSession();
          setStaffSession(null);
        }
      })
      .finally(() => {
        if (!cancelled) setIsAuthReady(true);
      });

    return () => {
      cancelled = true;
    };
  }, []);

  // Auto-logout when session expires
  useEffect(() => {
    if (!staffSession?.expiresAt) return undefined;
    const remainingMs = staffSession.expiresAt - Date.now();
    if (remainingMs <= 0) {
      logoutAdmin();
      return undefined;
    }
    const timeoutId = window.setTimeout(
      () => logoutAdmin(),
      Math.min(remainingMs, 2_147_483_647)
    );
    return () => window.clearTimeout(timeoutId);
  }, [logoutAdmin, staffSession]);

  const value = useMemo(
    () => ({
      staffSession,
      isAuthReady,
      adminToken: staffSession ? true : null,
      receptionCoordinatorToken:
        staffSession?.role === STAFF_ROLES.RECEPTION_COORDINATOR ? true : null,
      loginAdmin,
      loginReceptionCoordinator: loginAdmin,
      logoutAdmin,
      logoutReceptionCoordinator: logoutAdmin,
      isStaffAuthenticated: Boolean(staffSession),
      isAdminAuthenticated: Boolean(staffSession),
      isReceptionCoordinatorAuthenticated:
        staffSession?.role === STAFF_ROLES.RECEPTION_COORDINATOR,
    }),
    [isAuthReady, loginAdmin, logoutAdmin, staffSession]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
};
