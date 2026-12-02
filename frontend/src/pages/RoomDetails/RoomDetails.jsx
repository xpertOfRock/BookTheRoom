import { useEffect, useState } from "react";
import { useLocation, useNavigate, useParams } from "react-router-dom";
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
import { ROOM_CATEGORIES } from "../../components/rooms/subcomponents/Rooms/Room";

const SERVICE_FEE = 0.05;

const isoDay = (offsetDays) => new Date(Date.now() + offsetDays * 86400000).toISOString().split("T")[0];
const nightsBetween = (a, b) => Math.round((new Date(b) - new Date(a)) / 86400000);

function RoomDetails() {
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
          title="Room not found"
          description="It may have been removed. Choose another room of this hotel."
          actionLabel="Back to the hotel"
          onAction={() => navigate(`/hotels/${id}`)}
        />
      </Box>
    );
  }

  const { images = [], name, description, price, category } = room;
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
        {hotelName ? `Back to ${hotelName}` : "Back to the hotel"}
      </Button>

      <Flex mb={6} align="flex-end" justify="space-between" gap={3} wrap="wrap">
        <Box minW={0}>
          <Heading size="2xl" noOfLines={2}>
            {name}
          </Heading>
          <HStack mt={2} spacing={3}>
            <Badge colorScheme="brand" borderRadius="full" px={2.5} py={0.5} textTransform="none">
              {ROOM_CATEGORIES.get(category) ?? "Standard"}
            </Badge>
            <Text color="gray.500">Room №{number}</Text>
          </HStack>
        </Box>
      </Flex>

      <Grid templateColumns={{ base: "minmax(0, 1fr)", lg: "minmax(0, 2fr) minmax(0, 1fr)" }} gap={8} alignItems="start">
        <Stack spacing={8} minW={0}>
          <PhotoGallery images={images} alt={name} onOpen={setLightboxIndex} />
          <Box bg="white" borderRadius="card" boxShadow="card" p={{ base: 5, md: 8 }}>
            <Heading size="md" mb={3}>
              About this room
            </Heading>
            <Text color="gray.600" whiteSpace="pre-line">
              {description}
            </Text>
          </Box>
        </Stack>

        {/* Booking card */}
        <Box position={{ lg: "sticky" }} top="88px" bg="white" borderRadius="card" boxShadow="card" p={6}>
          <Text>
            <Text as="span" fontSize="3xl" fontWeight="bold" color="brand.700">
              ${price}
            </Text>{" "}
            <Text as="span" color="gray.500">
              / night
            </Text>
          </Text>

          <SimpleGrid columns={2} spacing={3} mt={5}>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                Check-in
              </FormLabel>
              <Input type="date" size="sm" borderRadius="md" value={checkIn} min={isoDay(0)} onChange={(e) => changeCheckIn(e.target.value)} />
            </FormControl>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                Check-out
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
                <Text>Check-out must be after check-in, and check-in can’t be in the past.</Text>
              </HStack>
            ) : availability === "checking" ? (
              <HStack color="gray.500" fontSize="sm">
                <Spinner size="xs" />
                <Text>Checking availability…</Text>
              </HStack>
            ) : availability === "free" ? (
              <HStack color="green.600" fontSize="sm">
                <Icon as={FaCheckCircle} />
                <Text>Available for your dates</Text>
              </HStack>
            ) : availability === "booked" ? (
              <Alert status="warning" borderRadius="md" fontSize="sm" py={2}>
                <AlertIcon />
                Already booked for these dates. Try other dates.
              </Alert>
            ) : null}
          </Box>

          {datesValid && (
            <Stack spacing={2} mt={4} fontSize="sm">
              <Flex justify="space-between">
                <Text color="gray.600">
                  ${price} × {nights} night{nights === 1 ? "" : "s"}
                </Text>
                <Text>${nightsTotal.toFixed(2)}</Text>
              </Flex>
              <Flex justify="space-between">
                <Text color="gray.600">Service fee (5%)</Text>
                <Text>${(nightsTotal * SERVICE_FEE).toFixed(2)}</Text>
              </Flex>
              <Divider />
              <Flex justify="space-between" fontWeight="bold" fontSize="md">
                <Text>Total</Text>
                <Text>${(nightsTotal * (1 + SERVICE_FEE)).toFixed(2)}</Text>
              </Flex>
              <Text color="gray.400" fontSize="xs">
                Meals and minibar can be added at the next step.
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
            Book this room
          </Button>
          <Text mt={2} fontSize="xs" color="gray.400" textAlign="center">
            You won’t be charged until you confirm the payment.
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
