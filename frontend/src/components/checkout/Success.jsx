import { Text } from "@chakra-ui/react";
import { FaCheckCircle } from "react-icons/fa";
import CheckoutResult from "./CheckoutResult";
import { isAuthorized } from "../../services/auth";

function Success() {
  return (
    <CheckoutResult
      icon={FaCheckCircle}
      color="green"
      title="Your room is booked!"
      actions={[
        isAuthorized()
          ? { to: "/profile", label: "View my bookings", primary: true }
          : { to: "/hotels", label: "Browse more hotels", primary: true },
        { to: "/", label: "Go home" },
      ]}
    >
      <Text>Payment was successful. We’ve sent a confirmation with all the details to your e-mail.</Text>
    </CheckoutResult>
  );
}

export default Success;
