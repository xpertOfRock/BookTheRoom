import i18n, { currentLocale } from "../../i18n";

// Review scores use a 1–10 scale (10 stars in the review form).
export const scoreLabel = (score) => {
  if (!score || score <= 0) return "";
  if (score >= 9) return i18n.t("comments.score.excellent");
  if (score >= 7) return i18n.t("comments.score.veryGood");
  if (score >= 5) return i18n.t("comments.score.okay");
  if (score >= 3) return i18n.t("comments.score.poor");
  return i18n.t("comments.score.terrible");
};

export const scoreColor = (score) => {
  if (score >= 8) return "green";
  if (score >= 5) return "brand";
  if (score >= 3) return "orange";
  return "red";
};

/** "just now", "5 minutes ago", "3 days ago", or a date for older reviews. */
export const timeAgo = (date) => {
  const seconds = Math.round((Date.now() - new Date(date).getTime()) / 1000);
  if (Number.isNaN(seconds)) return "";
  if (seconds < 60) return i18n.t("comments.justNow");
  // Intl says "5 хвилин тому" / "5 minutes ago" with the right plural form.
  const relative = new Intl.RelativeTimeFormat(currentLocale(), { numeric: "auto" });
  if (seconds < 3600) return relative.format(-Math.floor(seconds / 60), "minute");
  if (seconds < 86400) return relative.format(-Math.floor(seconds / 3600), "hour");
  if (seconds < 30 * 86400) return relative.format(-Math.floor(seconds / 86400), "day");
  return new Date(date).toLocaleDateString(currentLocale(), { day: "numeric", month: "short", year: "numeric" });
};
