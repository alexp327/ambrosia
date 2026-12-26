import { useEffect, useRef } from "react";
import { NavigationType, useLocation, useNavigationType } from "react-router";

/**
 * Opens a page at its top, where its title and cover are, rather than as far
 * down as the last one was scrolled. Going back is left to the browser, which
 * returns to where the reader was. A list's filters and pages share its path,
 * so changing them moves nothing.
 */
export function ScrollToTop() {
  const { pathname } = useLocation();
  const type = useNavigationType();
  const last = useRef(pathname);

  useEffect(() => {
    if (last.current === pathname) return;
    last.current = pathname;
    if (type !== NavigationType.Pop) window.scrollTo(0, 0);
  }, [pathname, type]);

  return null;
}
