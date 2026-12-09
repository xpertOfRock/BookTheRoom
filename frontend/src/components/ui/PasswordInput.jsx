import { forwardRef, useState } from "react";
import { Box, IconButton, Input, InputGroup, InputRightElement, Progress, Text } from "@chakra-ui/react";
import { FaEye, FaEyeSlash } from "react-icons/fa";
import { useTranslation } from "react-i18next";

const STRENGTH = [
  { label: "weak", color: "red" },
  { label: "fair", color: "orange" },
  { label: "good", color: "yellow" },
  { label: "strong", color: "green" },
  { label: "veryStrong", color: "green" },
];

/** Rough strength hint to guide the user; the backend password policy is the real rule. */
export function PasswordStrengthMeter({ password }) {
  const { t } = useTranslation();
  if (!password) return null;

  let score = 0;
  if (password.length >= 8) score++;
  if (/[A-Z]/.test(password) && /[a-z]/.test(password)) score++;
  if (/\d/.test(password)) score++;
  if (/[^A-Za-z0-9]/.test(password)) score++;
  const strength = STRENGTH[score];

  return (
    <Box mt={2}>
      <Progress value={(score + 1) * 20} size="xs" colorScheme={strength.color} borderRadius="full" />
      <Text fontSize="xs" mt={1} color="gray.500">
        {t("auth.strength.label", { value: t(`auth.strength.${strength.label}`) })}
        {score < 2 ? t("auth.strength.hint") : ""}
      </Text>
    </Box>
  );
}

/** Password field with a show/hide toggle. Accepts the same props as Chakra's Input. */
const PasswordInput = forwardRef(function PasswordInput(props, ref) {
  const { t } = useTranslation();
  const [visible, setVisible] = useState(false);

  return (
    <InputGroup>
      <Input ref={ref} type={visible ? "text" : "password"} pr="3rem" {...props} />
      <InputRightElement>
        <IconButton
          size="sm"
          variant="ghost"
          aria-label={visible ? t("auth.hidePassword") : t("auth.showPassword")}
          icon={visible ? <FaEyeSlash /> : <FaEye />}
          onClick={() => setVisible((v) => !v)}
          tabIndex={-1}
        />
      </InputRightElement>
    </InputGroup>
  );
});

export default PasswordInput;
