import axios from "axios";
import { getCurrentToken } from "./auth";
import i18n from "../i18n";

const API_URL = "https://localhost:6061/api/Chat";

export const postChat = async (data) => {
  try {
    const token = getCurrentToken();
    const response = await axios.post(API_URL, data, {
      headers: {
        'Authorization': `Bearer ${token}`,
        'Content-Type': 'application/json'
      },
    });
    return response;
  } catch (error) {
    console.error('Error creating hotel:', error.response ? error.response.data : error.message);
  }
};

export const fetchChatByApartmentId = async (apartmentId) => {  
  try {
    const token = getCurrentToken();
    const response = await axios.get(`${API_URL}/apartment-chats/${apartmentId}`, {
      headers: {
        'Authorization': `Bearer ${token}`,
      },
    });  
    console.log(response);
    return response.data;
  } catch (e) {
    console.error(e);
  }
};

export const fetchChatById = async (id) => {  
  try {
    const token = getCurrentToken();
    const response = await axios.get(`${API_URL}/${id}`, {
      headers: {
        'Authorization': `Bearer ${token}`,
      },
    });
    return response.data;
  } catch (e) {
    console.error(e);
    // Throw a readable reason instead of returning undefined (which used to surface as
    // "Cannot read properties of undefined" in the chat page).
    const status = e.response?.status;
    if (status === 401) throw new Error(i18n.t("errors.chatLogin"));
    if (status === 403) throw new Error(i18n.t("errors.chatForbidden"));
    if (status === 404) throw new Error(i18n.t("errors.chatNotFound"));
    throw new Error(i18n.t("errors.chatFailed"));
  }
};

// The limits the server checks too (see ChatAttachmentSettings): checked here first, so the user
// gets a clear message before uploading.
export const ATTACHMENT_LIMITS = {
  maxFiles: 5,
  mb: { image: 5, pdf: 10, text: 1 },
};

export const ATTACHMENT_ACCEPT = ".jpg,.jpeg,.png,.webp,.pdf,.txt,image/jpeg,image/png,image/webp,application/pdf,text/plain";

const fileKind = (file) => {
  const name = file.name.toLowerCase();
  if (/^image\/(jpeg|png|webp)$/.test(file.type) || /\.(jpe?g|png|webp)$/.test(name)) return "image";
  if (file.type === "application/pdf" || name.endsWith(".pdf")) return "pdf";
  if (file.type === "text/plain" || name.endsWith(".txt")) return "text";
  return null;
};

/** Returns an error text for the first file that can't be attached, or "" if all of them can. */
export const checkAttachments = (files) => {
  if (files.length > ATTACHMENT_LIMITS.maxFiles) return i18n.t("chat.tooManyFiles", { count: ATTACHMENT_LIMITS.maxFiles });
  for (const file of files) {
    const kind = fileKind(file);
    if (!kind) return i18n.t("chat.fileType", { name: file.name });
    const max = ATTACHMENT_LIMITS.mb[kind];
    if (file.size > max * 1024 * 1024) return i18n.t("chat.fileTooLarge", { name: file.name, max });
  }
  return "";
};

/**
 * A message with files. Text-only messages go through SignalR; files are uploaded here and the server
 * then delivers the message to everyone in the chat (including this tab) through SignalR as usual.
 */
export const sendMessageWithFiles = async (chatId, text, files) => {
  const form = new FormData();
  if (text) form.append("message", text);
  files.forEach((file) => form.append("files", file, file.name));

  try {
    const response = await axios.post(`${API_URL}/${chatId}/messages`, form, {
      headers: { Authorization: `Bearer ${getCurrentToken()}` },
    });
    return response.data;
  } catch (e) {
    console.error(e);
    const errors = e.response?.data?.ValidationErrors;
    throw new Error(errors ? `${i18n.t("chat.sendFilesFailed")} ${errors}` : i18n.t("chat.sendFilesFailed"));
  }
};

// Files are private, so they can't be plain <img src> links (an <img> can't send the login token).
// They are downloaded with the token and shown through a temporary local address (blob: URL).
// Kept for the whole visit: the same photo isn't downloaded again when the list re-renders.
const attachmentUrls = new Map();

export const fetchAttachmentUrl = (chatId, attachmentId) => {
  const key = `${chatId}/${attachmentId}`;
  if (!attachmentUrls.has(key)) {
    const promise = axios
      .get(`${API_URL}/${chatId}/attachments/${attachmentId}`, {
        headers: { Authorization: `Bearer ${getCurrentToken()}` },
        responseType: "blob",
      })
      .then((response) => URL.createObjectURL(response.data))
      .catch((e) => {
        attachmentUrls.delete(key); // allow a retry later
        throw e;
      });
    attachmentUrls.set(key, promise);
  }
  return attachmentUrls.get(key);
};