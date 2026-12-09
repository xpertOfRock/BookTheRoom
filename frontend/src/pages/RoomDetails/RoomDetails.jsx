import { useEffect, useState } from "react";
import { useLocation, useNavigate, useParams } from "react-router-dom";
import useTranslatedTexts from "../../hooks/useTranslatedTexts";
import TranslationNote from "../../components/ui/TranslationNote";
import Lightbox from "yet-another-react-lightbox";
import "yet-another-react-lightbox/styles.css";
import {
  Alert,
  AlertIcon,
  Badge,
  Box,
  Button,
  Divider,
  Flex,
  FormControl,
  FormLabel,
  Grid,
  Heading,
  HStack,
  Icon,
  Input,
  SimpleGrid,
  Skeleton,
  Spinner,
  Stack,
  Text,
} from "@chakra-ui/react";
import { FaArrowLeft, FaCheckCircle, FaTimesCircle } from "react-icons/fa";
import { fetchRoom, fetchRooms } from "../../services/rooms";
import PhotoGallery from "../../components/ui/PhotoGallery";
import EmptyState from "../../components/ui/EmptyState";
import useDebounce from "../../hooks/useDebounce";
import { useTranslation } from "react-i18next";
import { roomCategoryName } from "../../i18n/names";

const SERVICE_FEE = 0.05;

const isoDay = (offsetDays) => new Date(Date.now() + offsetDays * 86400000).toISOString().split("T")[0];
const nightsBetween = (a, b) => Math.round((new Date(b) - new Date(a)) / 86400000);

function RoomDetails() {
  const { t } = useTranslation();
  const { id, number } = useParams();
  const navigate = useNavigate();
  const { state } = useLocation();

  const [room, setRoom] = useState(null);
  const [loading, setLoading] = useState(true);
  const [lightboxIndex, setLightboxIndex] = useState(-1);

  // Dates come from the hotel page; a direct link gets sensible defaults instead of a redirect.
  const [checkIn, setCheckIn] = useState(state?.checkIn?.slice(0, 10) || isoDay(1));
  const [checkOut, setCheckOut] = useState(state?.checkOut?.slice(0, 10) || isoDay(2));
  const [availability, setAvailability] = useState("unknown"); // unknown | checking | free | booked

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    fetchRoom(id, number)
      .then((data) => !cancelled && setRoom(data || null))
      .finally(() => !cancelled && setLoading(false));
    return () => {
      cancelled = true;
    };
  }, [id, number]);

  const nights = nightsBetween(checkIn, checkOut);
  const datesValid = checkIn >= isoDay(0) && nights > 0;
  const debouncedDates = useDebounce(`${checkIn}|${checkOut}`, 300);

  // Ask the same endpoint the hotel page uses whether this room is free for the dates.
  useEffect(() => {
    const [inDate, outDate] = debouncedDates.split("|");
    if (!(inDate >= isoDay(0) && nightsBetween(inDate, outDate) > 0)) {
      setAvailability("unknown");
      return undefined;
    }
    let cancelled = false;
    setAvailability("checking");
    fetchRooms(id, { checkIn: inDate, checkOut: outDate })
      .then((rooms) => {
        if (cancelled) return;
        const free = (rooms || []).some((r) => String(r.number) === String(number));
        setAvailability(free ? "free" : "booked");
      })
      .catch(() => !cancelled && setAvailability("unknown"));
    return () => {
      cancelled = true;
    };
  }, [debouncedDates, id, number]);

  const changeCheckIn = (value) => {
    setCheckIn(value);
    // Keep at least one night.
    if (value >= checkOut) {
      const next = new Date(value);
      next.setDate(next.getDate() + 1);
      setCheckOut(next.toISOString().split("T")[0]);
    }
  };

  const texts = useTranslatedTexts(room ? `hotel/${id}/room/${number}` : null, { name: room?.name, description: room?.description });

  if (loading) {
    return (
      <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
        <Skeleton h="36px" w="40%" mb={6} />
        <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 2fr) minmax(0, 1fr)" }} gap={8}>
          <Skeleton h="432px" borderRadius="card" />
          <Skeleton h="360px" borderRadius="card" />
        </Grid>
      </Box>
    );
  }

  if (!room) {
    return (
      <Box maxW="xl" mx="auto" py={20} px={4}>
        <EmptyState
          title={t("rooms.notFound")}
          description={t("rooms.notFoundText")}
          actionLabel={t("rooms.backToHotel")}
          onAction={() => navigate(`/hotels/${id}`)}
        />
      </Box>
    );
  }

  const { images = [], name, price, category } = room;
  const hotelName = state?.hotel;
  const nightsTotal = datesValid ? price * nights : 0;

  const goToCheckout = () =>
    navigate("/checkout", {
      state: {
        hotelId: id,
        roomNumber: number,
        checkIn,
        checkOut,
        basePrice: price,
        roomName: name,
        hotelName,
        image: images.find(Boolean),
      },
    });

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={8}>
      <Button variant="ghost" size="sm" leftIcon={<FaArrowLeft />} onClick={() => navigate(`/hotels/${id}`)} mb={3} ml={-3}>
        {hotelName ? t("rooms.backTo", { name: hotelName }) : t("rooms.backToHotel")}
      </Button>

      <Flex mb={6} align="flex-end" justify="space-between" gap={3} wrap="wrap">
        <Box minW={0}>
          <Heading size="2xl" noOfLines={2}>
            {texts.name}
          </Heading>
          <HStack mt={2} spacing={3}>
            <Badge colorScheme="brand" borderRadius="full" px={2.5} py={0.5} textTransform="none">
              {roomCategoryName(category)}
            </Badge>
            <Text color="gray.500">{t("rooms.number", { number })}</Text>
          </HStack>
        </Box>
      </Flex>

      <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 2fr) minmax(0, 1fr)" }} gap={8} alignItems="start">
        <Stack spacing={8} minW={0}>
          <PhotoGallery images={images} alt={name} onOpen={setLightboxIndex} />
          <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 5, md: 8 }}>
            <Heading size="md" mb={3}>
              {t("rooms.about")}
            </Heading>
            <Text color="gray.600" whiteSpace="pre-line">
              {texts.description}
            </Text>
            <TranslationNote texts={texts} mt={3} />
          </Box>
        </Stack>

        {/* Booking card */}
        <Box position={{ lg: "sticky" }} top="88px" bg="white" borderRadius="card" boxShadow="card" p={6}>
          <Text>
            <Text as="span" fontSize="3xl" fontWeight="bold" color="brand.700">
              ${price}
            </Text>{" "}
            <Text as="span" color="gray.500">
              {t("listing.perNight")}
            </Text>
          </Text>

          <SimpleGrid columns={2} spacing={3} mt={5}>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                {t("rooms.checkIn")}
              </FormLabel>
              <Input type="date" size="sm" borderRadius="md" value={checkIn} min={isoDay(0)} onChange={(e) => changeCheckIn(e.target.value)} />
            </FormControl>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                {t("rooms.checkOut")}
              </FormLabel>
              <Input
                type="date"
                size="sm"
                borderRadius="md"
                value={checkOut}
                min={checkIn}
                onChange={(e) => setCheckOut(e.target.value)}
              />
            </FormControl>
          </SimpleGrid>

          <Box mt={3} minH="24px">
            {!datesValid ? (
              <HStack color="red.500" fontSize="sm">
                <Icon as={FaTimesCircle} />
                <Text>{t("rooms.datesInvalidFull")}</Text>
              </HStack>
            ) : availability === "checking" ? (
              <HStack color="gray.500" fontSize="sm">
                <Spinner size="xs" />
                <Text>{t("rooms.checking")}</Text>
              </HStack>
            ) : availability === "free" ? (
              <HStack color="green.600" fontSize="sm">
                <Icon as={FaCheckCircle} />
                <Text>{t("rooms.availableForDates")}</Text>
              </HStack>
            ) : availability === "booked" ? (
              <Alert status="warning" borderRadius="md" fontSize="sm" py={2}>
                <AlertIcon />
                {t("rooms.alreadyBooked")}
              </Alert>
            ) : null}
          </Box>

          {datesValid && (
            <Stack spacing={2} mt={4} fontSize="sm">
              <Flex justify="space-between">
                <Text color="gray.600">
                  ${price} × {t("rooms.nights", { count: nights })}
                </Text>
                <Text>${nightsTotal.toFixed(2)}</Text>
              </Flex>
              <Flex justify="space-between">
                <Text color="gray.600">{t("checkout.serviceFee")}</Text>
                <Text>${(nightsTotal * SERVICE_FEE).toFixed(2)}</Text>
              </Flex>
              <Divider />
              <Flex justify="space-between" fontWeight="bold" fontSize="md">
                <Text>{t("checkout.total")}</Text>
                <Text>${(nightsTotal * (1 + SERVICE_FEE)).toFixed(2)}</Text>
              </Flex>
              <Text color="gray.400" fontSize="xs">
                {t("rooms.extrasNextStep")}
              </Text>
            </Stack>
          )}

          <Button
            mt={5}
            w="full"
            size="lg"
            colorScheme="accent"
            onClick={goToCheckout}
            isDisabled={!datesValid || availability === "booked" || availability === "checking"}
          >
            {t("rooms.book")}
          </Button>
          <Text mt={2} fontSize="xs" color="gray.400" textAlign="center">
            {t("rooms.notCharged")}
          </Text>
        </Box>
      </Grid>

      <Lightbox
        open={lightboxIndex >= 0}
        close={() => setLightboxIndex(-1)}
        slides={images.filter(Boolean).map((src) => ({ src }))}
        index={Math.max(lightboxIndex, 0)}
      />
    </Box>
  );
}

export default RoomDetails;
