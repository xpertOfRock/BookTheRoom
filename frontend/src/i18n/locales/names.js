import i18n, { currentLocale } from "../index";

// Names that come from the backend in English (countries, room categories) shown in the site's language.
// Anything without a translation (a city, a newer value) is shown as it is.

/** "Ukraine" -> "Україна". The value sent to the API stays in English. */
export const countryName = (name) => (name ? i18n.t(`countries.${name}`, { defaultValue: name }) : name);

// Mirrors Core.Enums.RoomCategory on the backend.
export const ROOM_CATEGORY_IDS = [1, 2, 3, 4];

/** 1 -> "One bed" / "Одномісний". Unknown categories are shown as "Standard". */
export const roomCategoryName = (id) =>
  i18n.t(ROOM_CATEGORY_IDS.includes(Number(id)) ? `rooms.category.${id}` : "rooms.category.standard");

/** A date in the site's language, e.g. "9 Dec 2026" / "9 груд. 2026 р.". */
export const formatDate = (value, options = { day: "numeric", month: "short", year: "numeric" }) =>
  value ? new Date(value).toLocaleDateString(currentLocale(), options) : "";
