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
import { register, USER_UPDATED_EVENT } from "../../services/auth";
import AuthLayout from "./AuthLayout";
import PasswordInput, { PasswordStrengthMeter } from "../ui/PasswordInput";

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const MIN_PASSWORD = 5; // backend Identity policy (RequiredLength = 5)

const validate = (d) => ({
  firstName: !d.firstName.trim() && "Enter your first name",
  lastName: !d.lastName.trim() && "Enter your last name",
  email: !EMAIL_RE.test(d.email.trim()) && "Enter a valid e-mail",
  username:
    (d.username.trim().length < 3 && "At least 3 characters") ||
    (/\s/.test(d.username) && "No spaces, please"),
  phoneNumber: d.phoneNumber.replace(/\D/g, "").length < 12 && "Enter the full phone number",
  birthdate:
    (!d.birthdate && "Enter your birth date") ||
    (new Date(d.birthdate) > new Date() && "Birth date can’t be in the future"),
  password: d.password.length < MIN_PASSWORD && `At least ${MIN_PASSWORD} characters`,
  confirm: d.confirm !== d.password && "Passwords don’t match",
});

function Register() {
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

  const errors = validate(data);
  const hasErrors = Object.values(errors).some(Boolean);

  const field = (name) => ({
    name,
    value: data[name],
    onChange: (e) => setData((d) => ({ ...d, [name]: e.target.value })),
    onBlur: () => setTouched((t) => ({ ...t, [name]: true })),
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
      setError(err.message || "Registration failed. Please try again.");
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout title="Create your account" subtitle="It takes a minute. You can book right after.">
      <Stack as="form" spacing={4} onSubmit={handleSubmit} noValidate>
        <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
          <FormControl isRequired isInvalid={invalid("firstName")}>
            <FormLabel fontSize="sm">First name</FormLabel>
            <Input {...field("firstName")} autoComplete="given-name" autoFocus />
            <FormErrorMessage>{errors.firstName}</FormErrorMessage>
          </FormControl>
          <FormControl isRequired isInvalid={invalid("lastName")}>
            <FormLabel fontSize="sm">Last name</FormLabel>
            <Input {...field("lastName")} autoComplete="family-name" />
            <FormErrorMessage>{errors.lastName}</FormErrorMessage>
          </FormControl>
        </SimpleGrid>

        <FormControl isRequired isInvalid={invalid("email")}>
          <FormLabel fontSize="sm">E-mail</FormLabel>
          <Input {...field("email")} type="email" autoComplete="email" />
          <FormErrorMessage>{errors.email}</FormErrorMessage>
        </FormControl>

        <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
          <FormControl isRequired isInvalid={invalid("username")}>
            <FormLabel fontSize="sm">Username</FormLabel>
            <Input {...field("username")} autoComplete="username" />
            <FormErrorMessage>{errors.username}</FormErrorMessage>
          </FormControl>
          <FormControl isRequired isInvalid={invalid("birthdate")}>
            <FormLabel fontSize="sm">Birth date</FormLabel>
            <Input {...field("birthdate")} type="date" max={new Date().toISOString().split("T")[0]} />
            <FormErrorMessage>{errors.birthdate}</FormErrorMessage>
          </FormControl>
        </SimpleGrid>

        <FormControl isRequired isInvalid={invalid("phoneNumber")}>
          <FormLabel fontSize="sm">Phone</FormLabel>
          <InputMask mask="+38 (999) 999-99-99" {...field("phoneNumber")}>
            {(inputProps) => <Input {...inputProps} type="tel" autoComplete="tel" />}
          </InputMask>
          <FormErrorMessage>{errors.phoneNumber}</FormErrorMessage>
        </FormControl>

        <FormControl isRequired isInvalid={invalid("password")}>
          <FormLabel fontSize="sm">Password</FormLabel>
          <PasswordInput {...field("password")} autoComplete="new-password" />
          <PasswordStrengthMeter password={data.password} />
          <FormErrorMessage>{errors.password}</FormErrorMessage>
        </FormControl>

        <FormControl isRequired isInvalid={invalid("confirm")}>
          <FormLabel fontSize="sm">Repeat password</FormLabel>
          <PasswordInput {...field("confirm")} autoComplete="new-password" />
          <FormErrorMessage>{errors.confirm}</FormErrorMessage>
        </FormControl>

        {error && (
          <Alert status="error" borderRadius="md">
            <AlertIcon />
            {error}
          </Alert>
        )}

        <Button type="submit" size="lg" isLoading={loading} loadingText="Creating account" mt={2}>
          Create account
        </Button>

        <Text textAlign="center" color="gray.500" fontSize="sm">
          Already have an account?{" "}
          <Link as={RouterLink} to="/login" color="brand.600" fontWeight="semibold">
            Log in
          </Link>
        </Text>
      </Stack>
    </AuthLayout>
  );
}

export default Register;
