import { useState } from "react";
import { Link as RouterLink, useNavigate } from "react-router-dom";
import InputMask from "react-input-mask";
import {
  Alert,
  AlertIcon,
  Button,
  FormControl,
  FormErrorMessage,
  FormLabel,
  Input,
  Link,
  SimpleGrid,
  Stack,
  Text,
} from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import { register, USER_UPDATED_EVENT } from "../../services/auth";
import AuthLayout from "./AuthLayout";
import PasswordInput, { PasswordStrengthMeter } from "../ui/PasswordInput";

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const MIN_PASSWORD = 5; // backend Identity policy (RequiredLength = 5)

const validate = (d, t) => ({
  firstName: !d.firstName.trim() && t("auth.register.errors.firstName"),
  lastName: !d.lastName.trim() && t("auth.register.errors.lastName"),
  email: !EMAIL_RE.test(d.email.trim()) && t("auth.register.errors.email"),
  username:
    (d.username.trim().length < 3 && t("auth.register.errors.minLength", { count: 3 })) ||
    (/\s/.test(d.username) && t("auth.register.errors.noSpaces")),
  phoneNumber: d.phoneNumber.replace(/\D/g, "").length < 12 && t("auth.register.errors.phone"),
  birthdate:
    (!d.birthdate && t("auth.register.errors.birthdate")) ||
    (new Date(d.birthdate) > new Date() && t("auth.register.errors.birthdateFuture")),
  password: d.password.length < MIN_PASSWORD && t("auth.register.errors.minLength", { count: MIN_PASSWORD }),
  confirm: d.confirm !== d.password && t("auth.register.errors.confirm"),
});

function Register() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [data, setData] = useState({
    firstName: "",
    lastName: "",
    email: "",
    username: "",
    phoneNumber: "",
    birthdate: "",
    password: "",
    confirm: "",
  });
  const [touched, setTouched] = useState({});
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const errors = validate(data, t);
  const hasErrors = Object.values(errors).some(Boolean);

  const field = (name) => ({
    name,
    value: data[name],
    onChange: (e) => setData((d) => ({ ...d, [name]: e.target.value })),
    onBlur: () => setTouched((prev) => ({ ...prev, [name]: true })),
  });
  const invalid = (name) => Boolean(touched[name] && errors[name]);

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (hasErrors) {
      setTouched(Object.fromEntries(Object.keys(data).map((k) => [k, true])));
      return;
    }

    setLoading(true);
    setError("");
    try {
      const { confirm, ...payload } = data;
      await register({ ...payload, email: payload.email.trim(), username: payload.username.trim() });
      window.dispatchEvent(new Event(USER_UPDATED_EVENT));
      navigate("/", { replace: true });
    } catch (err) {
      // auth.register throws an Error with the server's message (e.g. "Email is already registered.").
      setError(err.message || t("auth.register.failed"));
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout title={t("auth.register.title")} subtitle={t("auth.register.subtitle")}>
      <Stack as="form" spacing={4} onSubmit={handleSubmit} noValidate>
        <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
          <FormControl isRequired isInvalid={invalid("firstName")}>
            <FormLabel fontSize="sm">{t("auth.firstName")}</FormLabel>
            <Input {...field("firstName")} autoComplete="given-name" autoFocus />
            <FormErrorMessage>{errors.firstName}</FormErrorMessage>
          </FormControl>
          <FormControl isRequired isInvalid={invalid("lastName")}>
            <FormLabel fontSize="sm">{t("auth.lastName")}</FormLabel>
            <Input {...field("lastName")} autoComplete="family-name" />
            <FormErrorMessage>{errors.lastName}</FormErrorMessage>
          </FormControl>
        </SimpleGrid>

        <FormControl isRequired isInvalid={invalid("email")}>
          <FormLabel fontSize="sm">{t("auth.email")}</FormLabel>
          <Input {...field("email")} type="email" autoComplete="email" />
          <FormErrorMessage>{errors.email}</FormErrorMessage>
        </FormControl>

        <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
          <FormControl isRequired isInvalid={invalid("username")}>
            <FormLabel fontSize="sm">{t("auth.username")}</FormLabel>
            <Input {...field("username")} autoComplete="username" />
            <FormErrorMessage>{errors.username}</FormErrorMessage>
          </FormControl>
          <FormControl isRequired isInvalid={invalid("birthdate")}>
            <FormLabel fontSize="sm">{t("auth.birthdate")}</FormLabel>
            <Input {...field("birthdate")} type="date" max={new Date().toISOString().split("T")[0]} />
            <FormErrorMessage>{errors.birthdate}</FormErrorMessage>
          </FormControl>
        </SimpleGrid>

        <FormControl isRequired isInvalid={invalid("phoneNumber")}>
          <FormLabel fontSize="sm">{t("auth.phone")}</FormLabel>
          <InputMask mask="+38 (999) 999-99-99" {...field("phoneNumber")}>
            {(inputProps) => <Input {...inputProps} type="tel" autoComplete="tel" />}
          </InputMask>
          <FormErrorMessage>{errors.phoneNumber}</FormErrorMessage>
        </FormControl>

        <FormControl isRequired isInvalid={invalid("password")}>
          <FormLabel fontSize="sm">{t("auth.password")}</FormLabel>
          <PasswordInput {...field("password")} autoComplete="new-password" />
          <PasswordStrengthMeter password={data.password} />
          <FormErrorMessage>{errors.password}</FormErrorMessage>
        </FormControl>

        <FormControl isRequired isInvalid={invalid("confirm")}>
          <FormLabel fontSize="sm">{t("auth.repeatPassword")}</FormLabel>
          <PasswordInput {...field("confirm")} autoComplete="new-password" />
          <FormErrorMessage>{errors.confirm}</FormErrorMessage>
        </FormControl>

        {error && (
          <Alert status="error" borderRadius="md">
            <AlertIcon />
            {error}
          </Alert>
        )}

        <Button type="submit" size="lg" isLoading={loading} loadingText={t("auth.register.loading")} mt={2}>
          {t("auth.register.submit")}
        </Button>

        <Text textAlign="center" color="gray.500" fontSize="sm">
          {t("auth.register.haveAccount")}{" "}
          <Link as={RouterLink} to="/login" color="brand.600" fontWeight="semibold">
            {t("nav.login")}
          </Link>
        </Text>
      </Stack>
    </AuthLayout>
  );
}

export default Register;
