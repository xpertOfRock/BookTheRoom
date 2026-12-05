import axios from "axios";
import { getCurrentToken } from "./auth";

// Admin API calls. Each returns { ok, data } or { ok: false, message } instead of swallowing
// errors, so the admin pages can show WHY an operation failed.
const API = "https://localhost:6061/api";

const authHeaders = (extra = {}) => ({ Authorization: `Bearer ${getCurrentToken()}`, ...extra });

// The backend answers errors in several shapes: Fail { message }, ProblemDetails { detail },
// validation { ValidationErrors | errors }, or a plain string.
const errorMessage = (error) => {
  const data = error.response?.data;
  if (!error.response) return "The server is not responding. Check your connection.";
  if (error.response.status === 401) return "Your session has expired. Please log in again.";
  if (error.response.status === 403) return "You don't have permission to do this.";
  if (typeof data === "string" && data) return data;
  if (data?.errors && typeof data.errors === "object" && !Array.isArray(data.errors)) {
    return Object.values(data.errors).flat().join(" ");
  }
  return data?.message || data?.ValidationErrors || data?.detail || data?.title || "Something went wrong.";
};

const call = async (request) => {
  try {
    const response = await request();
    return { ok: true, data: response.data };
  } catch (error) {
    console.error(error);
    return { ok: false, message: errorMessage(error) };
  }
};

const multipart = () => ({ headers: authHeaders({ "Content-Type": "multipart/form-data" }) });

// Hotels
export const adminListHotels = () =>
  call(() => axios.get(`${API}/hotel`, { params: { itemsCount: 1000, sortItem: "name", sortOrder: "asc" } }));
export const adminGetHotel = (id) => call(() => axios.get(`${API}/hotel/${id}`));
export const adminCreateHotel = (formData) => call(() => axios.post(`${API}/hotel`, formData, multipart()));
export const adminUpdateHotel = (id, formData) => call(() => axios.put(`${API}/hotel/${id}`, formData, multipart()));
export const adminDeleteHotel = (id) => call(() => axios.delete(`${API}/hotel/${id}`, { headers: authHeaders() }));

// Rooms (the admin list returns every room, booked or not)
export const adminListRooms = (hotelId) =>
  call(() => axios.get(`${API}/room/admin`, { params: { hotelId }, headers: authHeaders() }));
export const adminGetRoom = (hotelId, number) => call(() => axios.get(`${API}/room/${hotelId}/${number}`));
export const adminCreateRoom = (hotelId, formData) => call(() => axios.post(`${API}/room/${hotelId}`, formData, multipart()));
export const adminUpdateRoom = (hotelId, number, formData) =>
  call(() => axios.put(`${API}/room/${hotelId}/${number}`, formData, multipart()));
export const adminDeleteRoom = (hotelId, number) =>
  call(() => axios.delete(`${API}/room/${hotelId}/${number}`, { headers: authHeaders() }));

// Consistency monitor
export const adminGetConsistency = () => call(() => axios.get(`${API}/consistency`, { headers: authHeaders() }));
export const adminRunAudit = () => call(() => axios.post(`${API}/consistency/audit`, null, { headers: authHeaders() }));
export const adminApplyRepair = (id, action) =>
  call(() => axios.post(`${API}/consistency/${id}/repair/${action}`, null, { headers: authHeaders() }));
export const adminAnalyseDiscrepancy = (id) =>
  call(() => axios.post(`${API}/consistency/${id}/analysis`, null, { headers: authHeaders() }));
export const adminRetryDeadMessages = (queue) =>
  call(() => axios.post(`${API}/consistency/queues/${queue}/retry`, null, { headers: authHeaders() }));
export const adminDeleteDeadMessages = (queue) =>
  call(() => axios.delete(`${API}/consistency/queues/${queue}/dead`, { headers: authHeaders() }));
export const adminBreakData = (fault, orderId) =>
  call(() => axios.post(`${API}/consistency/faults/${fault}`, null, { params: { orderId }, headers: authHeaders() }));
