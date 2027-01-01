import { useEffect, useRef, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../context/AuthContext";
import { buildCasLoginUrl } from "../utils/config";

export default function SsoCallbackPage() {
  const navigate = useNavigate();
  const location = useLocation();
  const { loginAdmin } = useAuth();
  const [error, setError] = useState(null);
  const processedRef = useRef(false);

  useEffect(() => {
    if (processedRef.current) return;
    processedRef.current = true;

    const sessionExchange = window.__CAS_SESSION_EXCHANGE__;

    // Remove the bearer token from browser history before processing it.
    window.history.replaceState(null, "", location.pathname);

    if (!sessionExchange) {
      setError("No authentication token was received from the CAS service.");
      return;
    }

    sessionExchange
      .then((sessionData) => {
        delete window.__CAS_SESSION_EXCHANGE__;
        const session = loginAdmin(sessionData);
        sessionStorage.removeItem("cas_401_retry");
        sessionStorage.removeItem("cas_force_login");
        navigate(session.destination, { replace: true });
      })
      .catch((err) => {
        delete window.__CAS_SESSION_EXCHANGE__;
        console.error("SSO callback validation failed:", err);
        setError(
          err.response?.data?.message ||
          err.message ||
          "The CAS authentication response is invalid."
        );
      });

  }, [location.pathname, location.search, loginAdmin, navigate]);

  const handleRetryLogin = () => {
    window.location.replace(buildCasLoginUrl(true));
  };

  return (
    <main
      className="min-h-screen bg-gray-50 flex items-center justify-center p-4"
      dir="rtl"
    >
      <div className="max-w-md w-full bg-white rounded-xl shadow-lg p-6 sm:p-8 text-center border border-gray-100">
        <div className="flex justify-center mb-6">
          <img
            src="/sewedyLogo.png"
            alt="Elsewedy Logo"
            className="h-16 w-auto object-contain"
          />
        </div>

        {error ? (
          <div>
            <div className="w-12 h-12 bg-red-100 text-red-600 rounded-full flex items-center justify-center mx-auto mb-4">
              <span className="text-2xl" aria-hidden="true">×</span>
            </div>
            <h1 className="text-xl font-bold text-gray-900 mb-2">
              فشل تسجيل الدخول الموحد
            </h1>
            <p className="text-sm text-gray-600 mb-6">{error}</p>
            <div className="flex flex-col gap-3">
              <button
                type="button"
                onClick={handleRetryLogin}
                className="w-full bg-[#ef3131] hover:bg-[#d62828] text-white font-semibold py-2.5 px-4 rounded-lg transition-colors shadow-sm"
              >
                إعادة المحاولة عبر CAS Login
              </button>
              <button
                type="button"
                onClick={() => navigate("/", { replace: true })}
                className="w-full bg-gray-100 hover:bg-gray-200 text-gray-700 font-medium py-2.5 px-4 rounded-lg transition-colors"
              >
                العودة للرئيسية
              </button>
            </div>
          </div>
        ) : (
          <div>
            <div className="w-12 h-12 border-4 border-[#ef3131] border-t-transparent rounded-full animate-spin mx-auto mb-4" />
            <h1 className="text-xl font-bold text-gray-900 mb-2">
              جاري التحقق من تسجيل الدخول...
            </h1>
            <p className="text-sm text-gray-500">
              يتم الآن تهيئة جلستك وصلاحياتك وتوجيهك إلى لوحة التحكم الخاصة بك.
            </p>
          </div>
        )}
      </div>
    </main>
  );
}
