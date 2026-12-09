import { useEffect, useMemo, useRef, useState } from "react";
import { useLocation, useNavigate } from "react-router-dom";
import dropin from "braintree-web-drop-in";
import {
  Alert,
  AlertIcon,
  Box,
  Button,
  Divider,
  Flex,
  FormControl,
  FormErrorMessage,
  FormLabel,
  Grid,
  Heading,
  HStack,
  Icon,
  Image,
  Input,
  SimpleGrid,
  Skeleton,
  Stack,
  Switch,
  Tag,
  TagLabel,
  TagLeftIcon,
  Text,
  Tooltip,
  useToast,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaArrowLeft, FaCalendarAlt, FaCheck, FaLock } from "react-icons/fa";
import { getCurrentUser, isAuthorized } from "../../services/auth";
import { getClientToken, postOrder } from "../../services/orders";
import { fetchHotel } from "../../services/hotels";
import { formatServicePrice, serviceInfo, servicePriceForStay } from "../../constants/hotelServices";
import i18n, { currentLocale } from "../../i18n";
import { useTranslation } from "react-i18next";

// Core.Enums.ErrorStatuses.UnhandledError: returned when the payment outcome is unknown.
const UNKNOWN_PAYMENT_OUTCOME = 4;

// Must match CreateOrderCommandHandler: price * nights * 1.05 plus the paid extras (the fee is not taken from them).
const SERVICE_FEE = 0.05;

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

const formatDate = (d) =>
  new Date(d).toLocaleDateString(currentLocale(), { weekday: "short", day: "numeric", month: "short", year: "numeric" });

function Section({ step, title, children }) {
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 5, md: 7 }}>
      <HStack spacing={3} mb={5}>
        <Flex boxSize={7} borderRadius="full" bg="brand.600" color="white" align="center" justify="center" fontWeight="bold" fontSize="sm">
          {step}
        </Flex>
        <Heading size="md">{title}</Heading>
      </HStack>
      {children}
    </Box>
  );
}

function ExtraOption({ icon, title, price, total, description, isChecked, onChange }) {
  return (
    <Flex
      as="label"
      cursor="pointer"
      align="center"
      gap={3}
      p={4}
      borderWidth="2px"
      borderRadius="xl"
      borderColor={isChecked ? "brand.400" : "gray.100"}
      bg={isChecked ? "brand.50" : "white"}
      transition="all 0.15s"
      _hover={{ borderColor: "brand.300" }}
    >
      <Flex boxSize={10} borderRadius="lg" bg={isChecked ? "brand.100" : "gray.50"} color="brand.600" align="center" justify="center">
        <Icon as={icon} />
      </Flex>
      <Box flex="1">
        <Text fontWeight="semibold">{title}</Text>
        <Text fontSize="sm" color="gray.500">
          {price}
          {total ? ` · ${total}` : ""}
        </Text>
        {description && (
          <Text fontSize="xs" color="gray.400" mt={0.5}>
            {description}
          </Text>
        )}
      </Box>
      <Switch isChecked={isChecked} onChange={(e) => onChange(e.target.checked)} />
    </Flex>
  );
}

function Checkout() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const location = useLocation();
  const toast = useToast();

  const {
    hotelId,
    roomNumber,
    checkIn,
    checkOut,
    basePrice = 0,
    roomName = t("checkout.room"),
    hotelName,
    image,
  } = location.state || {};

  const currentUser = isAuthorized() ? getCurrentUser() : null;

  const [guest, setGuest] = useState({
    firstName: currentUser?.firstName || "",
    lastName: currentUser?.lastName || "",
    email: currentUser?.email || "",
    phone: currentUser?.phoneNumber || "",
  });
  // Facilities of the hotel: null while loading. The free ones are shown as included, the paid ones can be added.
  const [services, setServices] = useState(null);
  const [chosen, setChosen] = useState([]);
  const [touched, setTouched] = useState({});

  const [clientToken, setClientToken] = useState("");
  const [dropInInstance, setDropInInstance] = useState(null);
  const [paymentFormError, setPaymentFormError] = useState("");
  const dropInContainer = useRef(null);
  const [isProcessing, setIsProcessing] = useState(false);

  useEffect(() => {
    if (!hotelId || !roomNumber || !checkIn || !checkOut) navigate("/", { replace: true });
  }, [hotelId, roomNumber, checkIn, checkOut, navigate]);

  useEffect(() => {
    if (!hotelId) return;
    let cancelled = false;
    fetchHotel(hotelId).then((hotel) => {
      if (!cancelled) setServices(hotel?.services ?? []);
    });
    return () => {
      cancelled = true;
    };
  }, [hotelId]);

  const included = (services ?? []).filter((s) => !(Number(s.price) > 0));
  const paid = (services ?? []).filter((s) => Number(s.price) > 0);

  // Price breakdown (same formula as the backend).
  const price = useMemo(() => {
    const diff = Math.ceil((new Date(checkOut) - new Date(checkIn)) / 86400000);
    const nights = diff > 0 ? diff : 1;
    const nightsTotal = basePrice * nights;
    const fee = nightsTotal * SERVICE_FEE;
    const extras = (services ?? [])
      .filter((s) => chosen.includes(s.type) && Number(s.price) > 0)
      .map((s) => ({ type: s.type, amount: servicePriceForStay(s.type, s.price, nights) }));
    const extrasTotal = extras.reduce((sum, e) => sum + e.amount, 0);
    return { nights, nightsTotal, fee, extras, total: nightsTotal + fee + extrasTotal };
  }, [checkIn, checkOut, basePrice, services, chosen]);

  const toggleExtra = (type, on) => setChosen((c) => (on ? [...c, type] : c.filter((x) => x !== type)));

  // Braintree Drop-in.
  useEffect(() => {
    getClientToken().then((token) => {
      if (token) setClientToken(token);
      else setPaymentFormError(i18n.t("checkout.paymentFormFailed"));
    });
  }, []);

  // Drop-in must be created once per container; React StrictMode runs effects twice in dev.
  const dropInCreated = useRef(false);
  useEffect(() => {
    if (!clientToken || !dropInContainer.current || dropInCreated.current) return;
    dropInCreated.current = true;
    dropin.create(
      { authorization: clientToken, container: dropInContainer.current, card: { cardholderName: { required: true } } },
      (err, created) => {
        if (err) {
          console.error("Error creating Drop-In:", err);
          setPaymentFormError(i18n.t("checkout.paymentFormFailed"));
          return;
        }
        setDropInInstance(created);
      }
    );
  }, [clientToken]);

  const errors = {
    firstName: !guest.firstName.trim() && t("auth.register.errors.firstName"),
    lastName: !guest.lastName.trim() && t("auth.register.errors.lastName"),
    email: !EMAIL_RE.test(guest.email) && t("checkout.errors.email"),
    phone: guest.phone.replace(/\D/g, "").length < 7 && t("checkout.errors.phone"),
  };
  const hasErrors = Object.values(errors).some(Boolean);

  const field = (name) => ({
    name,
    value: guest[name],
    onChange: (e) => setGuest((g) => ({ ...g, [name]: e.target.value })),
    onBlur: () => setTouched((prev) => ({ ...prev, [name]: true })),
  });

  const handlePay = async () => {
    if (hasErrors) {
      setTouched({ firstName: true, lastName: true, email: true, phone: true });
      toast({ title: t("checkout.checkDetails"), description: t("forms.needAttention"), status: "warning", duration: 4000 });
      return;
    }
    if (!dropInInstance) {
      toast({ title: t("checkout.formLoading"), status: "info", duration: 3000 });
      return;
    }

    // Card form problems (incomplete number, expired card...) happen before anything is sent:
    // tell the user what to fix instead of sending them to the "failed" page.
    let nonce;
    try {
      ({ nonce } = await dropInInstance.requestPaymentMethod());
    } catch (error) {
      toast({
        title: t("checkout.checkCard"),
        description: error?.message || t("checkout.completeCard"),
        status: "warning",
        duration: 5000,
        isClosable: true,
      });
      return;
    }

    try {
      setIsProcessing(true);

      const response = await postOrder(hotelId, roomNumber, {
        NonceFromClient: nonce,
        Email: guest.email,
        FirstName: guest.firstName,
        LastName: guest.lastName,
        Number: guest.phone,
        Extras: price.extras.map((e) => e.type),
        CheckIn: checkIn,
        CheckOut: checkOut,
        CreatedAt: new Date().toISOString(),
      });

      if (response.status === 200) {
        navigate("/checkout/success", { state: { roomName, checkIn, checkOut } });
        return;
      }

      // Backend Fail result with ErrorStatuses.UnhandledError (4): the payment provider did not
      // answer, so the card MAY have been charged. Never show "payment failed" in that case.
      if (response.data?.status === UNKNOWN_PAYMENT_OUTCOME) {
        navigate("/checkout/pending", { state: { pending: true } });
        return;
      }

      // Known failure: show the server's reason (e.g. "Room is already booked for the selected
      // dates." or a declined card). 5xx details are internal, so show a generic text instead.
      const reason = response.status < 500 ? response.data?.message || response.data?.detail : undefined;

      navigate("/checkout/fail", {
        state: { reason: reason || t("checkout.ourSide") },
      });
    } catch (error) {
      // No response at all (connection dropped): the server may have processed the payment.
      console.error("Payment error:", error);
      navigate("/checkout/pending", { state: { pending: true } });
    } finally {
      setIsProcessing(false);
    }
  };

  if (!hotelId) return null;

  return (
    <Box maxW="6xl" mx="auto" px={{ base: 4, md: 8 }} py={{ base: 6, md: 10 }}>
      <Button variant="ghost" size="sm" leftIcon={<FaArrowLeft />} onClick={() => navigate(-1)} mb={3} ml={-3}>
        {t("checkout.backToRoom")}
      </Button>
      <Heading size="xl" mb={6}>
        {t("checkout.title")}
      </Heading>

      <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 3fr) minmax(0, 2fr)" }} gap={8} alignItems="start">
        <Stack spacing={6} minW={0}>
          <Section step={1} title={t("checkout.guestDetails")}>
            {currentUser && (
              <Text fontSize="sm" color="gray.500" mb={4}>
                {t("checkout.fromProfile")}
              </Text>
            )}
            <SimpleGrid columns={{ base: 1, sm: 2 }} spacing={4}>
              <FormControl isRequired isInvalid={touched.firstName && Boolean(errors.firstName)}>
                <FormLabel fontSize="sm">{t("auth.firstName")}</FormLabel>
                <Input {...field("firstName")} autoComplete="given-name" />
                <FormErrorMessage>{errors.firstName}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={touched.lastName && Boolean(errors.lastName)}>
                <FormLabel fontSize="sm">{t("auth.lastName")}</FormLabel>
                <Input {...field("lastName")} autoComplete="family-name" />
                <FormErrorMessage>{errors.lastName}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={touched.email && Boolean(errors.email)}>
                <FormLabel fontSize="sm">{t("auth.email")}</FormLabel>
                <Input {...field("email")} type="email" autoComplete="email" />
                <FormErrorMessage>{errors.email}</FormErrorMessage>
              </FormControl>
              <FormControl isRequired isInvalid={touched.phone && Boolean(errors.phone)}>
                <FormLabel fontSize="sm">{t("auth.phone")}</FormLabel>
                <Input {...field("phone")} type="tel" autoComplete="tel" placeholder="+380…" />
                <FormErrorMessage>{errors.phone}</FormErrorMessage>
              </FormControl>
            </SimpleGrid>
          </Section>

          <Section step={2} title={t("checkout.extras")}>
            {services === null ? (
              <Stack spacing={3}>
                <Skeleton h="28px" w="70%" borderRadius="md" />
                <Skeleton h="72px" borderRadius="xl" />
              </Stack>
            ) : services.length === 0 ? (
              <Text color="gray.500" fontSize="sm">
                {t("checkout.noFacilities")}
              </Text>
            ) : (
              <Stack spacing={5}>
                {included.length > 0 && (
                  <Box>
                    <HStack spacing={2} mb={2}>
                      <Icon as={FaCheck} color="green.500" />
                      <Text fontWeight="semibold" fontSize="sm">
                        {t("checkout.includedInPrice")}
                      </Text>
                    </HStack>
                    <Wrap spacing={2}>
                      {included.map(({ type, description }) => {
                        const { label, icon } = serviceInfo(type);
                        return (
                          <WrapItem key={type}>
                            <Tooltip label={description} isDisabled={!description} hasArrow>
                              <Tag size="md" variant="subtle" colorScheme="green" borderRadius="full">
                                <TagLeftIcon as={icon} />
                                <TagLabel>{label}</TagLabel>
                              </Tag>
                            </Tooltip>
                          </WrapItem>
                        );
                      })}
                    </Wrap>
                  </Box>
                )}
                {paid.length > 0 && (
                  <Box>
                    <Text fontWeight="semibold" fontSize="sm" mb={2}>
                      {t("checkout.addToStay")}
                    </Text>
                    <Stack spacing={3}>
                      {paid.map(({ type, price: servicePrice, description }) => {
                        const { label, icon } = serviceInfo(type);
                        const forStay = servicePriceForStay(type, servicePrice, price.nights);
                        return (
                          <ExtraOption
                            key={type}
                            icon={icon}
                            title={label}
                            price={formatServicePrice(servicePrice, type)}
                            total={forStay !== Number(servicePrice) ? t("checkout.forStay", { amount: forStay.toFixed(2) }) : ""}
                            description={description}
                            isChecked={chosen.includes(type)}
                            onChange={(on) => toggleExtra(type, on)}
                          />
                        );
                      })}
                    </Stack>
                  </Box>
                )}
              </Stack>
            )}
          </Section>

          <Section step={3} title={t("checkout.payment")}>
            {paymentFormError ? (
              <Alert status="error" borderRadius="md">
                <AlertIcon />
                {paymentFormError}
              </Alert>
            ) : (
              <>
                {!dropInInstance && <Skeleton h="180px" borderRadius="lg" />}
                <Box ref={dropInContainer} />
              </>
            )}
            <HStack mt={3} spacing={2} color="gray.500" fontSize="sm">
              <Icon as={FaLock} />
              <Text>{t("checkout.cardSafe")}</Text>
            </HStack>
          </Section>
        </Stack>

        {/* Summary */}
        <Box position={{ lg: "sticky" }} top="88px" bg="white" borderRadius="card" boxShadow="card" overflow="hidden">
          {image && <Image src={image} alt={roomName} h="160px" w="full" objectFit="cover" />}
          <Box p={6}>
            <Heading size="md">{roomName}</Heading>
            <Text color="gray.500" fontSize="sm" mt={1}>
              {hotelName ? `${hotelName} · ` : ""}{t("rooms.number", { number: roomNumber })}
            </Text>

            <HStack mt={4} spacing={3} align="flex-start" fontSize="sm">
              <Icon as={FaCalendarAlt} color="brand.500" mt={0.5} />
              <Box>
                <Text>
                  {formatDate(checkIn)} → {formatDate(checkOut)}
                </Text>
                <Text color="gray.500">
                  {t("rooms.nights", { count: price.nights })}
                </Text>
              </Box>
            </HStack>

            <Divider my={5} />

            <Stack spacing={2} fontSize="sm">
              <Flex justify="space-between">
                <Text color="gray.600">
                  ${basePrice} × {t("rooms.nights", { count: price.nights })}
                </Text>
                <Text>${price.nightsTotal.toFixed(2)}</Text>
              </Flex>
              <Flex justify="space-between">
                <Text color="gray.600">{t("checkout.serviceFee")}</Text>
                <Text>${price.fee.toFixed(2)}</Text>
              </Flex>
              {price.extras.map(({ type, amount }) => (
                <Flex key={type} justify="space-between">
                  <Text color="gray.600">{serviceInfo(type).label}</Text>
                  <Text>${amount.toFixed(2)}</Text>
                </Flex>
              ))}
              {included.length > 0 && (
                <Text fontSize="xs" color="green.600">
                  {t("checkout.included", { list: included.map(({ type }) => serviceInfo(type).label).join(", ") })}
                </Text>
              )}
              <Divider />
              <Flex justify="space-between" fontWeight="bold" fontSize="lg">
                <Text>{t("checkout.total")}</Text>
                <Text color="brand.700">${price.total.toFixed(2)}</Text>
              </Flex>
            </Stack>

            <Button
              mt={6}
              w="full"
              size="lg"
              colorScheme="accent"
              leftIcon={<FaLock />}
              onClick={handlePay}
              isLoading={isProcessing}
              loadingText={t("checkout.processing")}
              isDisabled={isProcessing || Boolean(paymentFormError)}
            >
              {t("checkout.pay", { amount: price.total.toFixed(2) })}
            </Button>
            <Text mt={2} fontSize="xs" color="gray.400" textAlign="center">
              {t("checkout.agree")}
            </Text>
          </Box>
        </Box>
      </Grid>
    </Box>
  );
}

export default Checkout;
