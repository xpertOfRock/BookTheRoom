import { useEffect, useMemo, useState } from "react";
import { Link as RouterLink, useSearchParams } from "react-router-dom";
import {
  Alert,
  AlertIcon,
  Avatar,
  Badge,
  Box,
  Button,
  Flex,
  Heading,
  HStack,
  IconButton,
  Input,
  InputGroup,
  InputLeftElement,
  Skeleton,
  Stack,
  Table,
  Tbody,
  Td,
  Text,
  Th,
  Thead,
  Tooltip,
  Tr,
  useToast,
} from "@chakra-ui/react";
import { FaBed, FaExternalLinkAlt, FaHotel, FaPen, FaPlus, FaSearch, FaTrash } from "react-icons/fa";
import useAdminData from "./useAdminData";
import HotelFormModal from "../../components/admin/HotelFormModal";
import ConfirmDialog from "../../components/admin/ConfirmDialog";
import EmptyState from "../../components/ui/EmptyState";
import { StarRating } from "../../components/ui/PropertyCard";
import { adminDeleteHotel, adminGetHotel } from "../../services/admin";

function AdminHotels() {
  const toast = useToast();
  const [params, setParams] = useSearchParams();
  const { hotels, rooms, loading, error, reload } = useAdminData();
  const [search, setSearch] = useState("");

  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null); // hotel details for the edit form
  const [loadingEditId, setLoadingEditId] = useState(null);
  const [deleting, setDeleting] = useState(null);
  const [deleteBusy, setDeleteBusy] = useState(false);

  const roomCount = useMemo(
    () => rooms.reduce((m, r) => m.set(r.hotelId, (m.get(r.hotelId) ?? 0) + 1), new Map()),
    [rooms]
  );

  const visible = hotels.filter((h) =>
    `${h.name} ${h.address}`.toLowerCase().includes(search.trim().toLowerCase())
  );

  const openCreate = () => {
    setEditing(null);
    setFormOpen(true);
  };

  const openEdit = async (id) => {
    setLoadingEditId(id);
    const result = await adminGetHotel(id);
    setLoadingEditId(null);
    if (!result.ok) {
      toast({ title: "Couldn't open the hotel", description: result.message, status: "error" });
      return;
    }
    setEditing(result.data);
    setFormOpen(true);
  };

  // ?new=1 and ?edit=<id> open the forms (used by links from the overview page).
  useEffect(() => {
    if (params.get("new")) openCreate();
    if (params.get("edit")) openEdit(Number(params.get("edit")));
    if (params.get("new") || params.get("edit")) setParams({}, { replace: true });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const onSaved = (message) => {
    toast({ title: message, status: "success", duration: 3000 });
    reload();
  };

  const confirmDelete = async () => {
    setDeleteBusy(true);
    const result = await adminDeleteHotel(deleting.id);
    setDeleteBusy(false);
    if (!result.ok) {
      toast({ title: "Couldn't delete the hotel", description: result.message, status: "error" });
      return;
    }
    toast({ title: `“${deleting.name}” deleted`, status: "success", duration: 3000 });
    setDeleting(null);
    reload();
  };

  return (
    <Stack spacing={6}>
      <Flex justify="space-between" align={{ base: "flex-start", sm: "center" }} direction={{ base: "column", sm: "row" }} gap={3}>
        <Box>
          <Heading size="lg">Hotels & rooms</Heading>
          <Text color="gray.500">Create, edit and delete hotels. Open a hotel to manage its rooms.</Text>
        </Box>
        <Button leftIcon={<FaPlus />} colorScheme="accent" onClick={openCreate}>
          Add hotel
        </Button>
      </Flex>

      <InputGroup maxW={{ md: "sm" }}>
        <InputLeftElement pointerEvents="none" color="gray.400">
          <FaSearch />
        </InputLeftElement>
        <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Find a hotel by name or location" bg="white" />
      </InputGroup>

      {error && (
        <Alert status="error" borderRadius="md">
          <AlertIcon />
          {error}
        </Alert>
      )}

      <Box bg="white" borderRadius="card" boxShadow="card" overflowX="auto">
        {loading ? (
          <Stack p={5} spacing={3}>
            {[0, 1, 2, 3].map((i) => (
              <Skeleton key={i} h="52px" borderRadius="md" />
            ))}
          </Stack>
        ) : visible.length === 0 ? (
          <Box p={6}>
            <EmptyState
              icon={FaHotel}
              title={search ? "No hotels match your search" : "No hotels yet"}
              description={search ? undefined : "Add the first hotel, then its rooms."}
              actionLabel={search ? "Clear search" : "Add hotel"}
              onAction={search ? () => setSearch("") : openCreate}
            />
          </Box>
        ) : (
          <Table size="sm" variant="simple">
            <Thead>
              <Tr>
                <Th py={4}>Hotel</Th>
                <Th>Location</Th>
                <Th>Class</Th>
                <Th isNumeric>Rooms</Th>
                <Th textAlign="right">Actions</Th>
              </Tr>
            </Thead>
            <Tbody>
              {visible.map((h) => {
                const count = roomCount.get(h.id) ?? 0;
                return (
                  <Tr key={h.id} _hover={{ bg: "gray.50" }}>
                    <Td py={3}>
                      <HStack spacing={3}>
                        <Avatar size="sm" borderRadius="md" src={h.preview !== "No Image" ? h.preview : undefined} icon={<FaHotel />} bg="brand.100" color="brand.500" />
                        <Box minW={0}>
                          <Text fontWeight="semibold" noOfLines={1}>
                            {h.name}
                          </Text>
                          <Text fontSize="xs" color="gray.400">
                            ID {h.id}
                          </Text>
                        </Box>
                      </HStack>
                    </Td>
                    <Td color="gray.600" whiteSpace="nowrap">
                      {h.address}
                    </Td>
                    <Td>
                      <StarRating value={h.rating} />
                    </Td>
                    <Td isNumeric>
                      {count > 0 ? count : <Badge colorScheme="orange">none</Badge>}
                    </Td>
                    <Td>
                      <HStack spacing={1} justify="flex-end">
                        <Button as={RouterLink} to={`/admin/hotels/${h.id}/rooms`} size="sm" variant="outline" leftIcon={<FaBed />}>
                          Rooms
                        </Button>
                        <Tooltip label="Edit hotel" hasArrow>
                          <IconButton size="sm" variant="ghost" icon={<FaPen />} aria-label={`Edit ${h.name}`} isLoading={loadingEditId === h.id} onClick={() => openEdit(h.id)} />
                        </Tooltip>
                        <Tooltip label="Open public page" hasArrow>
                          <IconButton as={RouterLink} to={`/hotels/${h.id}`} target="_blank" size="sm" variant="ghost" icon={<FaExternalLinkAlt />} aria-label={`Open ${h.name}`} />
                        </Tooltip>
                        <Tooltip label="Delete hotel" hasArrow>
                          <IconButton size="sm" variant="ghost" colorScheme="red" icon={<FaTrash />} aria-label={`Delete ${h.name}`} onClick={() => setDeleting({ ...h, roomCount: count })} />
                        </Tooltip>
                      </HStack>
                    </Td>
                  </Tr>
                );
              })}
            </Tbody>
          </Table>
        )}
      </Box>

      <HotelFormModal isOpen={formOpen} onClose={() => setFormOpen(false)} hotel={editing} onSaved={onSaved} />

      <ConfirmDialog
        isOpen={Boolean(deleting)}
        onClose={() => setDeleting(null)}
        onConfirm={confirmDelete}
        isLoading={deleteBusy}
        title={`Delete “${deleting?.name}”?`}
        confirmLabel="Delete hotel"
      >
        This permanently deletes the hotel{deleting?.roomCount ? ` and its ${deleting.roomCount} room(s)` : ""}, together with
        its photos. This can’t be undone. A hotel with upcoming or current bookings can’t be deleted until they’re completed
        or cancelled.
      </ConfirmDialog>
    </Stack>
  );
}

export default AdminHotels;
