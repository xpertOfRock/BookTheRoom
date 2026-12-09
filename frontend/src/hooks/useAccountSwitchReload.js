import { useEffect } from "react";
import { accountChangedElsewhere, rememberTabAccount } from "../services/auth";

// The login cookies are shared by every tab and window of the browser. When another tab
// signs in as someone else (or signs out), this tab would keep showing the old account
// while its requests and the chat already go out as the new one. So the tab reloads
// as soon as it is looked at again, or right away where the browser reports cookie changes.
export default function useAccountSwitchReload() {
  useEffect(() => {
    rememberTabAccount();

    const check = () => {
      if (document.visibilityState === "visible" && accountChangedElsewhere()) {
        window.location.reload();
      }
    };

    window.addEventListener("focus", check);
    document.addEventListener("visibilitychange", check);
    window.cookieStore?.addEventListener("change", check);

    return () => {
      window.removeEventListener("focus", check);
      document.removeEventListener("visibilitychange", check);
      window.cookieStore?.removeEventListener("change", check);
    };
  }, []);
}
