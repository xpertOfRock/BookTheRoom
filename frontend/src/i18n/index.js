import i18n from "i18next";
import LanguageDetector from "i18next-browser-languagedetector";
import { initReactI18next } from "react-i18next";
import axios from "axios";

import en from "./locales/en";
import uk from "./locales/uk";

// The languages of the site. The key is the i18next code, also sent to the API as Accept-Language.
export const LANGUAGES = {
  en: { label: "English", short: "EN", locale: "en-US" },
  uk: { label: "Українська", short: "UA", locale: "uk-UA" },
};

const STORAGE_KEY = "lang";

i18n
  .use(LanguageDetector)
  .use(initReactI18next)
  .init({
    resources: { en: { translation: en }, uk: { translation: uk } },
    supportedLngs: Object.keys(LANGUAGES),
    // "uk-UA" from the browser becomes "uk".
    nonExplicitSupportedLngs: true,
    load: "languageOnly",
    fallbackLng: "en",
    detection: {
      // The choice made on the site wins; the first visit follows the browser.
      order: ["localStorage", "navigator"],
      lookupLocalStorage: STORAGE_KEY,
      caches: ["localStorage"],
    },
    interpolation: { escapeValue: false },
    returnNull: false,
  });

/** The current language code: "en" or "uk". */
export const currentLanguage = () => (LANGUAGES[i18n.resolvedLanguage] ? i18n.resolvedLanguage : "en");

/** The locale for dates and numbers: "en-US" or "uk-UA". */
export const currentLocale = () => LANGUAGES[currentLanguage()].locale;

// The API answers in the same language (error messages, the assistant).
const applyLanguage = () => {
  const lang = currentLanguage();
  axios.defaults.headers.common["Accept-Language"] = lang;
  document.documentElement.lang = lang;
};

applyLanguage();
i18n.on("languageChanged", applyLanguage);

export default i18n;
