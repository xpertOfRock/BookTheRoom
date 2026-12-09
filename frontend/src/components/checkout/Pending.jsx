import { Stack, Text } from "@chakra-ui/react";
import { FaHourglassHalf } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import CheckoutResult from "./CheckoutResult";
import { isAuthorized } from "../../services/auth";

// Shown when the payment outcome is unknown (payment provider timeout or a lost response).
// The card may already be charged, so we must NOT tell the user that the payment failed:
// the backend reconciles the order with Braintree and either confirms or releases it.
function Pending() {
  const { t } = useTranslation();
  return (
    <CheckoutResult
      icon={FaHourglassHalf}
      color="orange"
      title={t("checkout.pending.title")}
      actions={[
        isAuthorized()
          ? { to: "/profile", label: "checkout.pending.check", primary: true }
          : { to: "/", label: "checkout.goHome", primary: true },
        { to: "/support", label: "checkout.contactSupport" },
      ]}
    >
      <Stack spacing={3}>
        <Text>
          {t("checkout.pending.noAnswer")} <b>{t("checkout.pending.dontPay")}</b>
        </Text>
        <Text>
          {t("checkout.pending.text")}
        </Text>
      </Stack>
    </CheckoutResult>
  );
}

export default Pending;
