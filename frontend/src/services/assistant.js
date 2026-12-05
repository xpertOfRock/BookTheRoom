import axios from "axios";
import { getCurrentToken, isAuthorized } from "./auth";

const API = "https://localhost:6061/api/assistant";

// Any page can open the chat, optionally with a first question: openAssistant("Find me a room by the sea").
export const ASSISTANT_OPEN_EVENT = "assistant:open";
export const openAssistant = (question) => window.dispatchEvent(new CustomEvent(ASSISTANT_OPEN_EVENT, { detail: question }));

/** False when the assistant is switched off on the server (no API key). */
export const isAssistantAvailable = async () => {
  try {
    return Boolean((await axios.get(API)).data.isAvailable);
  } catch {
    return false;
  }
};

/** messages: [{ role: "user" | "assistant", text }], the new question last. Returns { ok, text, rooms } or { ok: false, message }. */
export const askAssistant = async (messages, signal) => {
  try {
    // A visitor sends no token; an expired one is refreshed by the axios interceptor.
    const headers = isAuthorized() ? { Authorization: `Bearer ${getCurrentToken()}` } : {};
    const { data } = await axios.post(API, { messages }, { headers, signal, timeout: 120000 });
    return { ok: true, text: data.text, rooms: data.rooms ?? [] };
  } catch (error) {
    if (axios.isCancel(error)) return { ok: false, cancelled: true };
    const status = error.response?.status;
    const data = error.response?.data;
    return {
      ok: false,
      message:
        status === 429
          ? "Too many questions at once. Please wait a minute."
          : (status === 503 && data?.detail) || (status === 400 && data?.message) || "The assistant didn’t answer. Please try again.",
    };
  }
};
