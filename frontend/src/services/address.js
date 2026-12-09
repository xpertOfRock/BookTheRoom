import axios from "axios";
import { getCurrentToken } from "./auth";
import i18n from "../i18n";

// Address <-> coordinates (the backend talks to OpenStreetMap and caches the answers).
const API = "https://localhost:6061/api/address";

const call = async (request) => {
  try {
    const response = await request();
    return { ok: true, data: response.data };
  } catch (error) {
    const status = error.response?.status;
    const data = error.response?.data;
    const message =
      status === 404
        ? typeof data === "string" ? data : i18n.t("errors.nothingHere")
        : status === 503
          ? data?.detail || i18n.t("errors.mapUnavailable")
          : status === 401
            ? i18n.t("errors.sessionExpired")
            : status === 429
              ? i18n.t("errors.tooMany")
              : typeof data === "string" && data
                ? data
                : i18n.t("errors.mapUnreachable");
    return { ok: false, status, message };
  }
};

const headers = () => ({ Authorization: `Bearer ${getCurrentToken()}` });

/** The address at a point: { latitude, longitude, formattedAddress, country, state, city, street, postalCode }. */
export const reverseGeocode = (latitude, longitude) =>
  call(() => axios.get(`${API}/reverse`, { params: { latitude, longitude }, headers: headers() }));

/** Places that match a text query, best first (same shape as reverseGeocode). */
export const searchAddress = (query, limit = 5) =>
  call(() => axios.get(`${API}/search`, { params: { query, limit }, headers: headers() }));
