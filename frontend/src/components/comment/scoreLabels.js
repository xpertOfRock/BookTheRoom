// Review scores use a 1–10 scale (10 stars in the review form).
export const scoreLabel = (score) => {
  if (!score || score <= 0) return "";
  if (score >= 9) return "Excellent";
  if (score >= 7) return "Very good";
  if (score >= 5) return "Okay";
  if (score >= 3) return "Poor";
  return "Terrible";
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
  const ago = (n, unit) => `${n} ${unit}${n === 1 ? "" : "s"} ago`;
  if (seconds < 60) return "just now";
  if (seconds < 3600) return ago(Math.floor(seconds / 60), "minute");
  if (seconds < 86400) return ago(Math.floor(seconds / 3600), "hour");
  if (seconds < 30 * 86400) return ago(Math.floor(seconds / 86400), "day");
  return new Date(date).toLocaleDateString("en-US", { day: "numeric", month: "short", year: "numeric" });
};
