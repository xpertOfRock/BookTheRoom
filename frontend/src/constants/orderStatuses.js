// Mirrors Core.Enums.OrderStatus on the backend (stored as int).
export const ORDER_STATUSES = {
  0: {
    label: "Active",
    colorScheme: "blue",
    hint: "You are staying there right now.",
  },
  1: {
    label: "Upcoming",
    colorScheme: "green",
    hint: "Paid and confirmed. Waiting for your check-in date.",
  },
  2: {
    label: "Completed",
    colorScheme: "gray",
    hint: "Your stay is over. Leave a review for the hotel!",
  },
  3: {
    label: "Cancelled",
    colorScheme: "red",
    hint: "The payment did not go through, the room was released.",
  },
  4: {
    label: "Confirming payment",
    colorScheme: "orange",
    hint: "We are confirming the payment with the bank. This takes up to 20 minutes.",
  },
};

export const getOrderStatus = (status) =>
  ORDER_STATUSES[status] ?? { label: "Unknown", colorScheme: "gray", hint: "" };
