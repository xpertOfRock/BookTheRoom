import { useState } from "react";
import { Link as RouterLink, useLocation, useNavigate } from "react-router-dom";
import {
  Alert,
  AlertIcon,
  Button,
  Flex,
  FormControl,
  FormLabel,
  Input,
  InputGroup,
  InputLeftElement,
  Link,
  Stack,
  Text,
} from "@chakra-ui/react";
import { FaUser } from "react-icons/fa";
import { login, USER_UPDATED_EVENT } from "../../services/auth";
import AuthLayout from "./AuthLayout";
import PasswordInput from "../ui/PasswordInput";

function Login() {
  const navigate = useNavigate();
  const { state } = useLocation();

  const [emailOrUsername, setEmailOrUsername] = useState(state?.email ?? "");
  const [password, setPassword] = useState("");
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (!emailOrUsername.trim() || !password) {
      setError("Enter your e-mail or username and password.");
      return;
    }

    setLoading(true);
    setError("");
    try {
      await login(emailOrUsername.trim(), password);
      // Update the navbar without reloading the whole page.
      window.dispatchEvent(new Event(USER_UPDATED_EVENT));
      navigate(state?.from ?? "/", { replace: true });
    } catch (err) {
      setError(err.message || "Login failed. Please check your credentials.");
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout title="Welcome back" subtitle="Log in to manage your bookings and chats.">
      {state?.notice && (
        <Alert status="success" borderRadius="md" mb={5}>
          <AlertIcon />
          {state.notice}
        </Alert>
      )}

      <Stack as="form" spacing={5} onSubmit={handleSubmit} noValidate>
        <FormControl>
          <FormLabel fontSize="sm">E-mail or username</FormLabel>
          <InputGroup>
            <InputLeftElement pointerEvents="none" color="gray.400">
              <FaUser />
            </InputLeftElement>
            <Input
              value={emailOrUsername}
              onChange={(e) => setEmailOrUsername(e.target.value)}
              autoComplete="username"
              autoFocus={!state?.email}
            />
          </InputGroup>
        </FormControl>

        <FormControl>
          <Flex justify="space-between" align="baseline">
            <FormLabel fontSize="sm">Password</FormLabel>
            <Link as={RouterLink} to="/forgot-password" state={{ email: emailOrUsername.includes("@") ? emailOrUsername : "" }} fontSize="sm" color="brand.600">
              Forgot password?
            </Link>
          </Flex>
          <PasswordInput
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
            autoFocus={Boolean(state?.email)}
          />
        </FormControl>

        {error && (
          <Alert status="error" borderRadius="md">
            <AlertIcon />
            {error}
          </Alert>
        )}

        <Button type="submit" size="lg" isLoading={loading} loadingText="Logging in">
          Log in
        </Button>

        <Text textAlign="center" color="gray.500" fontSize="sm">
          New to BookTheRoom?{" "}
          <Link as={RouterLink} to="/register" color="brand.600" fontWeight="semibold">
            Create an account
          </Link>
        </Text>
      </Stack>
    </AuthLayout>
  );
}

export default Login;
