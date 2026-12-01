import { Text } from "@chakra-ui/react";
import { useLocation } from "react-router-dom";
import { FaTimesCircle } from "react-icons/fa";
import CheckoutResult from "./CheckoutResult";

function Fail() {
  const { state } = useLocation();

  return (
    <CheckoutResult
      icon={FaTimesCircle}
      color="red"
      title="The booking was not completed"
      actions={[
        { to: "/hotels", label: "Choose another room", primary: true },
        { to: "/support", label: "Contact support" },
      ]}
    >
      <Text>{state?.reason || "Your card was not charged. Please check the details and try again."}</Text>
    </CheckoutResult>
  );
}

export default Fail;
