import i18n from "../i18n";

// Mirrors Core.Enums.OrderStatus on the backend (stored as int).
// The texts are in the "orderStatus" section of the translations.
export const ORDER_STATUSES = {
  0: { key: "active", colorScheme: "blue" },
  1: { key: "upcoming", colorScheme: "green" },
  2: { key: "completed", colorScheme: "gray" },
  3: { key: "cancelled", colorScheme: "red" },
  4: { key: "confirmingPayment", colorScheme: "orange" },
};

export const getOrderStatus = (status) => {
  const known = ORDER_STATUSES[status];
  if (!known) return { label: i18n.t("orderStatus.unknown"), colorScheme: "gray", hint: "" };
  return {
    label: i18n.t(`orderStatus.${known.key}.label`),
    hint: i18n.t(`orderStatus.${known.key}.hint`),
    colorScheme: known.colorScheme,
  };
};
