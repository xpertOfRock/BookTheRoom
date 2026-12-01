import { useEffect } from "react";
import { useLocation } from "react-router-dom";

// React Router keeps the scroll position between pages; start each new page at the top.
function ScrollToTop() {
  const { pathname } = useLocation();

  useEffect(() => {
    window.scrollTo({ top: 0, behavior: "instant" });
  }, [pathname]);

  return null;
}

export default ScrollToTop;
