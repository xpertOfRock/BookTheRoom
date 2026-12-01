import { Stack, Text } from "@chakra-ui/react";
import { FaHourglassHalf } from "react-icons/fa";
import CheckoutResult from "./CheckoutResult";
import { isAuthorized } from "../../services/auth";

// Shown when the payment outcome is unknown (payment provider timeout or a lost response).
// The card may already be charged, so we must NOT tell the user that the payment failed:
// the backend reconciles the order with Braintree and either confirms or releases it.
function Pending() {
  return (
    <CheckoutResult
      icon={FaHourglassHalf}
      color="orange"
      title="We’re confirming your payment"
      actions={[
        isAuthorized()
          ? { to: "/profile", label: "Check my bookings", primary: true }
          : { to: "/", label: "Go home", primary: true },
        { to: "/support", label: "Contact support" },
      ]}
    >
      <Stack spacing={3}>
        <Text>
          We didn’t get a final answer from the payment provider. Please{" "}
          <b>don’t pay again</b> for the same room.
        </Text>
        <Text>
          If the payment went through, the booking will be confirmed automatically in about 15–20
          minutes. Otherwise the room will be released and your card won’t be charged.
        </Text>
      </Stack>
    </CheckoutResult>
  );
}

export default Pending;
