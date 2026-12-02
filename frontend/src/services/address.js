import axios from "axios";
import { getCurrentToken } from "./auth";

// Address <-> coordinates (the backend talks to OpenStreetMap or Google, so no map key lives in the browser).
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
        ? typeof data === "string" ? data : "Nothing found here."
        : status === 503
          ? data?.detail || "The map service is not available right now. Try again in a minute."
          : status === 401
            ? "Your session has expired. Please log in again."
            : status === 429
              ? "Too many requests. Wait a few seconds and try again."
              : typeof data === "string" && data
                ? data
                : "Couldn't reach the map service.";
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
