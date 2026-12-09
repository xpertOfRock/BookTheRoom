import { useEffect, useState } from "react";
import { useTranslation } from "react-i18next";
import { fetchTranslation } from "../services/translation";

/**
 * Texts written by admins and hosts, in the language the site is shown in.
 * The original is shown at once; when the translation arrives it replaces it, and the guest can switch back.
 *
 * path: which texts ("hotel/5", "hotel/5/room/101", "apartment/7"), null while the page is loading.
 * original: { name, description } as they came from the API.
 */
export default function useTranslatedTexts(path, { name, description }) {
  const { i18n } = useTranslation();
  const language = i18n.resolvedLanguage;

  const [translation, setTranslation] = useState(null);
  const [translating, setTranslating] = useState(false);
  const [showOriginal, setShowOriginal] = useState(false);

  useEffect(() => {
    setTranslation(null);
    setShowOriginal(false);
    if (!path || !description) return undefined;

    const controller = new AbortController();
    setTranslating(true);
    fetchTranslation(path, language, controller.signal).then((data) => {
      if (controller.signal.aborted) return;
      // Not translated = already in this language, or the translator is unavailable: keep the original.
      setTranslation(data?.isTranslated ? data : null);
      setTranslating(false);
    });

    return () => {
      controller.abort();
      setTranslating(false);
    };
    // The original texts are dependencies too: after an edit the new text is translated.
  }, [path, language, name, description]);

  const showTranslation = Boolean(translation) && !showOriginal;

  return {
    name: showTranslation && translation.name ? translation.name : name,
    description: showTranslation ? translation.description : description,
    translating,
    isTranslated: Boolean(translation),
    showingOriginal: showOriginal,
    toggle: () => setShowOriginal((value) => !value),
  };
}
