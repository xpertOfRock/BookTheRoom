import { useCallback, useEffect, useState } from "react";
import { adminListHotels, adminListRooms } from "../../services/admin";
import i18n from "../../i18n";

/** Hotels + all rooms for the admin pages, with a reload() after create/update/delete. */
export default function useAdminData() {
  const [hotels, setHotels] = useState([]);
  const [rooms, setRooms] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const reload = useCallback(async () => {
    setLoading(true);
    setError("");
    const [h, r] = await Promise.all([adminListHotels(), adminListRooms()]);
    if (!h.ok || !r.ok) {
      setError((!h.ok ? h.message : r.message) || i18n.t("admin.loadFailed"));
    } else {
      setHotels(h.data.hotels ?? []);
      setRooms(r.data.rooms ?? []);
    }
    setLoading(false);
  }, []);

  useEffect(() => {
    reload();
  }, [reload]);

  return { hotels, rooms, loading, error, reload };
}
