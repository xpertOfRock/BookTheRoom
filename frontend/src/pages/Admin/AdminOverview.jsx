import { useMemo } from "react";
import { Link as RouterLink } from "react-router-dom";
import {
  Alert,
  AlertIcon,
  Box,
  Button,
  Flex,
  Heading,
  HStack,
  Icon,
  SimpleGrid,
  Skeleton,
  Stack,
  Text,
} from "@chakra-ui/react";
import { FaBed, FaDollarSign, FaExclamationTriangle, FaHotel, FaPlus } from "react-icons/fa";
import useAdminData from "./useAdminData";

function Stat({ icon, label, value, hint }) {
  return (
    <Box bg="white" borderRadius="card" boxShadow="card" p={5}>
      <HStack spacing={3} mb={3}>
        <Flex boxSize={10} borderRadius="lg" bg="brand.50" color="brand.600" align="center" justify="center">
          <Icon as={icon} />
        </Flex>
        <Text color="gray.500" fontSize="sm">
          {label}
        </Text>
      </HStack>
      <Text fontSize="3xl" fontWeight="bold">
        {value}
      </Text>
      {hint && (
        <Text fontSize="xs" color="gray.400">
          {hint}
        </Text>
      )}
    </Box>
  );
}

function AdminOverview() {
  const { hotels, rooms, loading, error } = useAdminData();

  const stats = useMemo(() => {
    const roomsByHotel = rooms.reduce((m, r) => m.set(r.hotelId, (m.get(r.hotelId) ?? 0) + 1), new Map());
    const withoutRooms = hotels.filter((h) => !roomsByHotel.get(h.id));
    const withoutPhotos = hotels.filter((h) => !h.preview || h.preview === "No Image");
    const avgPrice = rooms.length ? rooms.reduce((s, r) => s + Number(r.price), 0) / rooms.length : 0;
    return { withoutRooms, withoutPhotos, avgPrice };
  }, [hotels, rooms]);

  return (
    <Stack spacing={8}>
      <Flex justify="space-between" align={{ base: "flex-start", sm: "center" }} direction={{ base: "column", sm: "row" }} gap={3}>
        <Box>
          <Heading size="lg">Overview</Heading>
          <Text color="gray.500">Hotels and rooms available for booking.</Text>
        </Box>
        <Button as={RouterLink} to="/admin/hotels?new=1" leftIcon={<FaPlus />} colorScheme="accent">
          Add hotel
        </Button>
      </Flex>

      {error && (
        <Alert status="error" borderRadius="md">
          <AlertIcon />
          {error}
        </Alert>
      )}

      <SimpleGrid columns={{ base: 1, sm: 3 }} spacing={5}>
        {loading ? (
          [0, 1, 2].map((i) => <Skeleton key={i} h="130px" borderRadius="card" />)
        ) : (
          <>
            <Stat icon={FaHotel} label="Hotels" value={hotels.length} />
            <Stat icon={FaBed} label="Rooms" value={rooms.length} hint={hotels.length ? `${(rooms.length / hotels.length).toFixed(1)} per hotel on average` : undefined} />
            <Stat icon={FaDollarSign} label="Average price" value={`$${stats.avgPrice.toFixed(0)}`} hint="per night, across all rooms" />
          </>
        )}
      </SimpleGrid>

      {!loading && (stats.withoutRooms.length > 0 || stats.withoutPhotos.length > 0) && (
        <Box bg="white" borderRadius="card" boxShadow="card" p={6}>
          <HStack mb={4} spacing={2}>
            <Icon as={FaExclamationTriangle} color="orange.400" />
            <Heading size="sm">Needs attention</Heading>
          </HStack>
          <Stack spacing={3}>
            {stats.withoutRooms.map((h) => (
              <Flex key={`rooms-${h.id}`} justify="space-between" align="center" gap={3}>
                <Text>
                  <b>{h.name}</b> has no rooms, so guests can’t book it.
                </Text>
                <Button as={RouterLink} to={`/admin/hotels/${h.id}/rooms?new=1`} size="sm" variant="outline" flexShrink={0}>
                  Add a room
                </Button>
              </Flex>
            ))}
            {stats.withoutPhotos.map((h) => (
              <Flex key={`photos-${h.id}`} justify="space-between" align="center" gap={3}>
                <Text>
                  <b>{h.name}</b> has no photos.
                </Text>
                <Button as={RouterLink} to={`/admin/hotels?edit=${h.id}`} size="sm" variant="outline" flexShrink={0}>
                  Add photos
                </Button>
              </Flex>
            ))}
          </Stack>
        </Box>
      )}
    </Stack>
  );
}

export default AdminOverview;
