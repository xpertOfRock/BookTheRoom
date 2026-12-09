import { Text } from "@chakra-ui/react";
import { useLocation } from "react-router-dom";
import { FaTimesCircle } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import CheckoutResult from "./CheckoutResult";

function Fail() {
  const { t } = useTranslation();
  const { state } = useLocation();

  return (
    <CheckoutResult
      icon={FaTimesCircle}
      color="red"
      title={t("checkout.fail.title")}
      actions={[
        { to: "/hotels", label: "checkout.fail.another", primary: true },
        { to: "/support", label: "checkout.contactSupport" },
      ]}
    >
      <Text>{state?.reason || t("checkout.fail.text")}</Text>
    </CheckoutResult>
  );
}

export default Fail;
