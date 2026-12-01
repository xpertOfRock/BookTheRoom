import { useEffect, useState } from "react";

// Returns `value` after it has stopped changing for `delay` ms.
// Used for search inputs so the API is not called on every keystroke.
export default function useDebounce(value, delay = 400) {
  const [debounced, setDebounced] = useState(value);

  useEffect(() => {
    const timer = setTimeout(() => setDebounced(value), delay);
    return () => clearTimeout(timer);
  }, [value, delay]);

  return debounced;
}
