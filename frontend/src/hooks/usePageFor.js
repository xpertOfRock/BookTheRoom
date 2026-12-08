import { useState } from "react";

/**
 * Current page of a list whose search, sorting and filters are described by `queryKey`.
 * Any change of the key starts from page 1 at once, without an extra request that a
 * "reset the page in an effect" approach would make.
 */
function usePageFor(queryKey) {
  const [paging, setPaging] = useState({ key: queryKey, page: 1 });
  const page = paging.key === queryKey ? paging.page : 1;

  const setPage = (next) => {
    setPaging({ key: queryKey, page: next });
    window.scrollTo({ top: 0, behavior: "smooth" });
  };

  return [page, setPage];
}

export default usePageFor;
