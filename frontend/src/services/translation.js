import axios from "axios";

// Descriptions of hotels, rooms and apartments in the site's language (the backend asks its LibreTranslate and caches).
const API = "https://localhost:6061/api/translation";

/**
 * path: "hotel/5", "hotel/5/room/101" or "apartment/7".
 * Returns { language, isTranslated, sourceLanguage, name, description } or null when there is no translation
 * (the translator is off or still starting): the page then simply keeps the original text.
 */
export const fetchTranslation = async (path, language, signal) => {
  try {
    const { data } = await axios.get(`${API}/${path}`, { headers: { "Accept-Language": language }, signal });
    return data;
  } catch {
    return null;
  }
};
