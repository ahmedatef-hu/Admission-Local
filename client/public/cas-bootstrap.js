// Run before the application bundle so CAS bearer tokens never remain in the
// address bar, browser history, or referrer URL while React initializes.
(() => {
  const url = new URL(window.location.href);
  if (url.pathname !== "/sso-callback") return;

  const token =
    url.searchParams.get("token") ||
    url.searchParams.get("accessToken") ||
    url.searchParams.get("jwtToken");

  if (!token) return;

  url.searchParams.delete("token");
  url.searchParams.delete("accessToken");
  url.searchParams.delete("jwtToken");
  const cleanUrl = `${url.pathname}${url.search}${url.hash}`;
  window.history.replaceState(null, "", cleanUrl);

  // Keep the bearer inside this closure. The React application receives only
  // the server-produced session metadata after the HttpOnly cookie is set.
  const sessionExchange = fetch("/api/Auth/sso/exchange", {
    method: "POST",
    credentials: "include",
    headers: {
      Authorization: `Bearer ${token}`,
      "Content-Type": "application/json",
    },
  }).then(async (response) => {
    const payload = await response.json().catch(() => ({}));
    if (!response.ok) {
      throw new Error(
        payload.detail ||
        payload.message ||
        (response.status === 503
          ? "The Admission API is not configured on the server."
          : "The CAS authentication response is invalid.")
      );
    }
    return payload;
  });

  Object.defineProperty(window, "__CAS_SESSION_EXCHANGE__", {
    value: sessionExchange,
    configurable: true,
    enumerable: false,
    writable: false,
  });

})();
