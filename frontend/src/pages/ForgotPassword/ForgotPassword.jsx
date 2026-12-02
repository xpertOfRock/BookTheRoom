import { useEffect, useState } from "react";
import { Link as RouterLink, useLocation, useNavigate } from "react-router-dom";
import {
  Alert,
  AlertIcon,
  Box,
  Button,
  Flex,
  FormControl,
  FormErrorMessage,
  FormHelperText,
  FormLabel,
  HStack,
  Input,
  Link,
  PinInput,
  PinInputField,
  Stack,
  Text,
} from "@chakra-ui/react";
import { FaArrowLeft } from "react-icons/fa";
import AuthLayout from "../../components/authorization/AuthLayout";
import PasswordInput, { PasswordStrengthMeter } from "../../components/ui/PasswordInput";
import { requestPasswordReset, resetPassword, verifyPasswordResetCode } from "../../services/auth";

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const MIN_PASSWORD = 5; // backend Identity policy (RequiredLength = 5)

const STEPS = ["E-mail", "Code", "New password"];

function StepIndicator({ step }) {
  return (
    <HStack spacing={2} mb={6}>
      {STEPS.map((label, i) => (
        <Box key={label} flex="1">
          <Box h="4px" borderRadius="full" bg={i <= step ? "brand.500" : "gray.200"} transition="background 0.2s" />
          <Text mt={1} fontSize="xs" color={i <= step ? "brand.600" : "gray.400"} fontWeight={i === step ? "bold" : "normal"}>
            {label}
          </Text>
        </Box>
      ))}
    </HStack>
  );
}

function ForgotPassword() {
  const navigate = useNavigate();
  const { state } = useLocation();

  const [step, setStep] = useState(0);
  const [email, setEmail] = useState(state?.email ?? "");
  const [code, setCode] = useState("");
  const [resetToken, setResetToken] = useState("");
  const [password, setPassword] = useState("");
  const [confirm, setConfirm] = useState("");
  const [error, setError] = useState("");
  const [info, setInfo] = useState("");
  const [loading, setLoading] = useState(false);
  const [resendIn, setResendIn] = useState(0);

  // Countdown for the "Send a new code" button.
  useEffect(() => {
    if (resendIn <= 0) return undefined;
    const timer = setTimeout(() => setResendIn((s) => s - 1), 1000);
    return () => clearTimeout(timer);
  }, [resendIn]);

  const sendCode = async () => {
    setLoading(true);
    setError("");
    const result = await requestPasswordReset(email.trim());
    setLoading(false);

    if (result.ok) {
      setInfo(result.data.message);
      setResendIn(result.data.resendAfterSeconds ?? 60);
      setCode("");
      setStep(1);
      return;
    }
    // Cooldown still running: go to the code step anyway (the previous code is still valid).
    if (result.status === 429) {
      setResendIn(result.data.retryAfterSeconds ?? 60);
      setStep(1);
      setInfo("We've already sent you a code. Check your inbox (and the spam folder).");
      return;
    }
    setError(result.data.message || "Something went wrong. Please try again.");
  };

  const submitEmail = (e) => {
    e.preventDefault();
    if (!EMAIL_RE.test(email.trim())) {
      setError("Enter a valid e-mail.");
      return;
    }
    sendCode();
  };

  const submitCode = async (value = code) => {
    if (value.length !== 6) return;
    setLoading(true);
    setError("");
    const result = await verifyPasswordResetCode(email.trim(), value);
    setLoading(false);

    if (result.ok) {
      setResetToken(result.data.resetToken);
      setStep(2);
      return;
    }
    setCode("");
    setError(result.data.message || "Wrong code.");
  };

  const passwordError =
    password && password.length < MIN_PASSWORD
      ? `Use at least ${MIN_PASSWORD} characters.`
      : confirm && confirm !== password
        ? "Passwords don't match."
        : "";

  const submitPassword = async (e) => {
    e.preventDefault();
    if (!password || passwordError || password !== confirm) {
      setError(passwordError || "Repeat the new password.");
      return;
    }
    setLoading(true);
    setError("");
    const result = await resetPassword(email.trim(), resetToken, password);
    setLoading(false);

    if (result.ok) {
      navigate("/login", { replace: true, state: { email: email.trim(), notice: result.data.message } });
      return;
    }
    // The reset token expired: start over from the e-mail step.
    if ((result.data.message || "").toLowerCase().includes("expired")) {
      setStep(0);
    }
    setError(result.data.message || "Could not change the password.");
  };

  return (
    <AuthLayout
      title="Reset your password"
      subtitle={
        step === 0
          ? "Enter the e-mail of your account and we'll send you a 6-digit code."
          : step === 1
            ? `Enter the code we sent to ${email.trim()}.`
            : "Choose a new password for your account."
      }
    >
      <StepIndicator step={step} />

      {info && step === 1 && !error && (
        <Alert status="info" borderRadius="md" mb={5} fontSize="sm">
          <AlertIcon />
          {info}
        </Alert>
      )}
      {error && (
        <Alert status="error" borderRadius="md" mb={5} fontSize="sm">
          <AlertIcon />
          {error}
        </Alert>
      )}

      {step === 0 && (
        <Stack as="form" spacing={5} onSubmit={submitEmail} noValidate>
          <FormControl>
            <FormLabel fontSize="sm">E-mail</FormLabel>
            <Input type="email" value={email} onChange={(e) => setEmail(e.target.value)} autoComplete="email" autoFocus />
          </FormControl>
          <Button type="submit" size="lg" isLoading={loading} loadingText="Sending">
            Send code
          </Button>
        </Stack>
      )}

      {step === 1 && (
        <Stack spacing={6}>
          <HStack justify="center">
            <PinInput
              otp
              size="lg"
              value={code}
              onChange={setCode}
              onComplete={submitCode}
              isDisabled={loading}
              autoFocus
              focusBorderColor="brand.500"
            >
              {Array.from({ length: 6 }, (_, i) => (
                <PinInputField key={i} />
              ))}
            </PinInput>
          </HStack>
          <Button size="lg" onClick={() => submitCode()} isLoading={loading} isDisabled={code.length !== 6}>
            Verify code
          </Button>
          <Flex justify="space-between" fontSize="sm" color="gray.500" wrap="wrap" gap={2}>
            <Link onClick={() => { setStep(0); setError(""); }} color="brand.600">
              Change e-mail
            </Link>
            {resendIn > 0 ? (
              <Text>Send a new code in {resendIn} s</Text>
            ) : (
              <Link onClick={sendCode} color="brand.600" fontWeight="semibold">
                Send a new code
              </Link>
            )}
          </Flex>
          <Text fontSize="xs" color="gray.400" textAlign="center">
            The code is valid for 10 minutes. Didn’t get it? Check the spam folder.
          </Text>
        </Stack>
      )}

      {step === 2 && (
        <Stack as="form" spacing={5} onSubmit={submitPassword} noValidate>
          <FormControl isInvalid={Boolean(password) && password.length < MIN_PASSWORD}>
            <FormLabel fontSize="sm">New password</FormLabel>
            <PasswordInput value={password} onChange={(e) => setPassword(e.target.value)} autoComplete="new-password" autoFocus />
            <PasswordStrengthMeter password={password} />
            <FormErrorMessage>Use at least {MIN_PASSWORD} characters.</FormErrorMessage>
            {!password && <FormHelperText>At least {MIN_PASSWORD} characters. Longer is safer.</FormHelperText>}
          </FormControl>
          <FormControl isInvalid={Boolean(confirm) && confirm !== password}>
            <FormLabel fontSize="sm">Repeat new password</FormLabel>
            <PasswordInput value={confirm} onChange={(e) => setConfirm(e.target.value)} autoComplete="new-password" />
            <FormErrorMessage>Passwords don’t match.</FormErrorMessage>
          </FormControl>
          <Button type="submit" size="lg" isLoading={loading} loadingText="Saving">
            Change password
          </Button>
          <Text fontSize="xs" color="gray.400" textAlign="center">
            You’ll be signed out on all devices.
          </Text>
        </Stack>
      )}

      <Button as={RouterLink} to="/login" variant="link" size="sm" leftIcon={<FaArrowLeft />} mt={8}>
        Back to log in
      </Button>
    </AuthLayout>
  );
}

export default ForgotPassword;
