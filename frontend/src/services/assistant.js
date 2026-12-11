import axios from "axios";
import { getCurrentToken, isAuthorized } from "./auth";
import i18n from "../i18n";

const API = "https://localhost:6061/api/assistant";
const OPERATOR_KEY = "assistant-operator-key";

// Any page can open the chat, optionally with a first question: openAssistant("Find me a room by the sea").
export const ASSISTANT_OPEN_EVENT = "assistant:open";
export const openAssistant = (question) => window.dispatchEvent(new CustomEvent(ASSISTANT_OPEN_EVENT, { detail: question }));

// The operator's key lives only in this tab and goes in a header: it never becomes a part of the conversation.
export const getOperatorKey = () => {
  try {
    return sessionStorage.getItem(OPERATOR_KEY) || "";
  } catch {
    return "";
  }
};

export const setOperatorKey = (key) => {
  try {
    if (key) sessionStorage.setItem(OPERATOR_KEY, key);
    else sessionStorage.removeItem(OPERATOR_KEY);
  } catch {
    // Private mode: the key works only until the page is reloaded.
  }
};

/** False when the assistant is switched off on the server (no API key). */
export const isAssistantAvailable = async () => {
  try {
    return Boolean((await axios.get(API)).data.isAvailable);
  } catch {
    return false;
  }
};

/**
 * messages: [{ role: "user" | "assistant", text, signature? }], the new question last; dates: { checkIn, checkOut } or null.
 * Returns { ok, text, signature, rooms, isOperator, askDates } or { ok: false, message, wrongKey? }.
 */
export const askAssistant = async (messages, dates, signal) => {
  try {
    // A visitor sends no token; an expired one is refreshed by the axios interceptor.
    const headers = isAuthorized() ? { Authorization: `Bearer ${getCurrentToken()}` } : {};
    const operatorKey = getOperatorKey();
    if (operatorKey) headers["X-Assistant-Key"] = operatorKey;

    const body = { messages, checkIn: dates?.checkIn || null, checkOut: dates?.checkOut || null };
    const { data } = await axios.post(API, body, { headers, signal, timeout: 120000 });
    return { ok: true, text: data.text, signature: data.signature, rooms: data.rooms ?? [], isOperator: Boolean(data.isOperator), askDates: Boolean(data.askDates) };
  } catch (error) {
    if (axios.isCancel(error)) return { ok: false, cancelled: true };
    const status = error.response?.status;
    const data = error.response?.data;
    return {
      ok: false,
      wrongKey: status === 403,
      message:
        status === 429
          ? i18n.t("assistant.tooMany")
          : (status === 503 && data?.detail) || ((status === 400 || status === 403) && data?.message) || i18n.t("assistant.noAnswer"),
    };
  }
};
