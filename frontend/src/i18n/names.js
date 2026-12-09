import i18n, { currentLocale } from "./index";

// Names that come from the backend in English (countries, room categories) shown in the site's language.
// Anything without a translation (a city, a newer value) is shown as it is.

/** "Ukraine" -> "Україна". The value sent to the API stays in English. */
export const countryName = (name) => (name ? i18n.t(`countries.${name}`, { defaultValue: name }) : name);

// Cities and regions as stored in the database (English, as OpenStreetMap returns them) -> the site's language.
// Read from the bundle directly: names may contain dots, which t() would take for nested keys.
const places = () => i18n.getResourceBundle(i18n.resolvedLanguage || "en", "translation")?.places ?? {};

/** "Tokyo" -> "Токіо"; a country too. Unknown names (streets, new cities) are shown as they are. */
export const placeName = (name) => {
  const key = name?.trim();
  if (!key) return name;
  return places()[key] ?? countryName(key);
};

/**
 * "Japan, Tokyo, Tokyo, 1-1-1 Uchisaiwaicho, Chiyoda, 100-8558" -> "Японія, Токіо, 1-1-1 Uchisaiwaicho, Chiyoda, 100-8558".
 * The country, the region and the city are translated; the street and the postal code stay as written.
 * A part repeating the previous one (the region named like its city) is shown once.
 */
export const localizeAddress = (address) => {
  if (!address) return address;
  const parts = address.split(",").map((part) => part.trim()).filter(Boolean).map(placeName);
  return parts.filter((part, index) => index === 0 || part !== parts[index - 1]).join(", ");
};

/**
 * Search text for the API. Places are stored in English, so "Швеція" or "Токіо" would find nothing:
 * a Ukrainian country, region or city name (also the beginning of one, "Швец") is replaced by the English one.
 * Anything else (a hotel name, Latin text) is sent as typed.
 */
export const searchTerm = (text) => {
  const query = text?.trim().toLocaleLowerCase("uk");
  if (!query || query.length < 2 || !/[Ѐ-ӿ]/.test(query)) return text;

  const { countries = {}, places: names = {} } = i18n.getResourceBundle("uk", "translation") ?? {};
  // Exact name first, then a name starting with the text, then one containing it.
  const rank = (uk) => {
    const name = uk.toLocaleLowerCase("uk");
    return name === query ? 0 : name.startsWith(query) ? 1 : name.includes(query) ? 2 : 3;
  };
  const best = [...Object.entries(countries), ...Object.entries(names)]
    .map(([english, uk]) => ({ english, rank: rank(uk) }))
    .filter((place) => place.rank < 3)
    .sort((a, b) => a.rank - b.rank)[0];

  return best ? best.english : text;
};

// Mirrors Core.Enums.RoomCategory on the backend.
export const ROOM_CATEGORY_IDS = [1, 2, 3, 4];

/** 1 -> "One bed" / "Одномісний". Unknown categories are shown as "Standard". */
export const roomCategoryName = (id) =>
  i18n.t(ROOM_CATEGORY_IDS.includes(Number(id)) ? `rooms.category.${id}` : "rooms.category.standard");

/** A date in the site's language, e.g. "9 Dec 2026" / "9 груд. 2026 р.". */
export const formatDate = (value, options = { day: "numeric", month: "short", year: "numeric" }) =>
  value ? new Date(value).toLocaleDateString(currentLocale(), options) : "";
