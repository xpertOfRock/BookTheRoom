import { Text } from "@chakra-ui/react";
import { FaCheckCircle } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import CheckoutResult from "./CheckoutResult";
import { isAuthorized } from "../../services/auth";

function Success() {
  const { t } = useTranslation();
  return (
    <CheckoutResult
      icon={FaCheckCircle}
      color="green"
      title={t("checkout.success.title")}
      actions={[
        isAuthorized()
          ? { to: "/profile", label: "checkout.success.view", primary: true }
          : { to: "/hotels", label: "checkout.success.more", primary: true },
        { to: "/", label: "checkout.goHome" },
      ]}
    >
      <Text>{t("checkout.success.text")}</Text>
    </CheckoutResult>
  );
}

export default Success;
