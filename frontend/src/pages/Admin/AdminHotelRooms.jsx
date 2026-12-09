import { useCallback, useEffect, useState } from "react";
import { Link as RouterLink, useParams, useSearchParams } from "react-router-dom";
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
import { FaArrowLeft, FaBed, FaExternalLinkAlt, FaPen, FaPlus, FaTrash } from "react-icons/fa";
import RoomFormModal from "../../components/admin/RoomFormModal";
import ConfirmDialog from "../../components/admin/ConfirmDialog";
import EmptyState from "../../components/ui/EmptyState";
import { StarRating } from "../../components/ui/PropertyCard";
import { useTranslation } from "react-i18next";
import { ROOM_CATEGORY_IDS, roomCategoryName } from "../../i18n/names";
import { adminDeleteRoom, adminGetHotel, adminGetRoom, adminListRooms } from "../../services/admin";

function AdminHotelRooms() {
  const { t } = useTranslation();
  const { id } = useParams();
  const hotelId = Number(id);
  const toast = useToast();
  const [params, setParams] = useSearchParams();

  const [hotel, setHotel] = useState(null);
  const [rooms, setRooms] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const [formOpen, setFormOpen] = useState(false);
  const [editing, setEditing] = useState(null);
  const [loadingEdit, setLoadingEdit] = useState(null);
  const [deleting, setDeleting] = useState(null);
  const [deleteBusy, setDeleteBusy] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    setError("");
    const [h, r] = await Promise.all([adminGetHotel(hotelId), adminListRooms(hotelId)]);
    if (!h.ok) setError(h.message);
    else if (!r.ok) setError(r.message);
    else {
      setHotel(h.data);
      setRooms(r.data.rooms ?? []);
    }
    setLoading(false);
  }, [hotelId]);

  useEffect(() => {
    load();
  }, [load]);

  // ?new=1 opens the "new room" form (link from the overview page).
  useEffect(() => {
    if (params.get("new")) {
      setEditing(null);
      setFormOpen(true);
      setParams({}, { replace: true });
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const openEdit = async (number) => {
    setLoadingEdit(number);
    const result = await adminGetRoom(hotelId, number);
    setLoadingEdit(null);
    if (!result.ok) {
      toast({ title: t("admin.rooms.openFailed"), description: result.message, status: "error" });
      return;
    }
    setEditing(result.data);
    setFormOpen(true);
  };

  const onSaved = (message) => {
    toast({ title: message, status: "success", duration: 3000 });
    load();
  };

  const confirmDelete = async () => {
    setDeleteBusy(true);
    const result = await adminDeleteRoom(hotelId, deleting.number);
    setDeleteBusy(false);
    if (!result.ok) {
      toast({ title: t("admin.rooms.deleteFailed"), description: result.message, status: "error" });
      return;
    }
    toast({ title: t("admin.rooms.deleted", { number: deleting.number }), status: "success", duration: 3000 });
    setDeleting(null);
    load();
  };

  return (
    <Stack spacing={6}>
      <Box>
        <Button as={RouterLink} to="/admin/hotels" variant="ghost" size="sm" leftIcon={<FaArrowLeft />} ml={-3} mb={2}>
          {t("hotels.all")}
        </Button>
        <Flex justify="space-between" align={{ base: "flex-start", sm: "flex-end" }} direction={{ base: "column", sm: "row" }} gap={3}>
          <Box minW={0}>
            {hotel ? (
              <>
                <Heading size="lg" noOfLines={1}>
                  {hotel.name}
                </Heading>
                <HStack spacing={3} mt={1} color="gray.500" fontSize="sm" wrap="wrap">
                  <StarRating value={hotel.rating} />
                  <Text>{hotel.address}</Text>
                </HStack>
              </>
            ) : (
              <Skeleton h="40px" w="260px" />
            )}
          </Box>
          <HStack>
            <Button as={RouterLink} to={`/hotels/${hotelId}`} target="_blank" variant="outline" leftIcon={<FaExternalLinkAlt />}>
              {t("admin.rooms.publicPage")}
            </Button>
            <Button
              leftIcon={<FaPlus />}
              colorScheme="accent"
              onClick={() => {
                setEditing(null);
                setFormOpen(true);
              }}
              isDisabled={!hotel}
            >
              {t("admin.overview.addRoom")}
            </Button>
          </HStack>
        </Flex>
      </Box>

      {error && (
        <Alert status="error" borderRadius="md">
          <AlertIcon />
          {error}
        </Alert>
      )}

      <Box bg="white" borderRadius="card" boxShadow="card" overflowX="auto">
        {loading ? (
          <Stack p={5} spacing={3}>
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} h="52px" borderRadius="md" />
            ))}
          </Stack>
        ) : rooms.length === 0 ? (
          <Box p={6}>
            <EmptyState
              icon={FaBed}
              title={t("admin.rooms.none")}
              description={t("admin.rooms.noneText")}
              actionLabel={t("admin.rooms.addFirst")}
              onAction={() => {
                setEditing(null);
                setFormOpen(true);
              }}
            />
          </Box>
        ) : (
          <Table size="sm">
            <Thead>
              <Tr>
                <Th py={4}>{t("admin.rooms.columns.room")}</Th>
                <Th>{t("admin.rooms.columns.category")}</Th>
                <Th isNumeric>{t("admin.rooms.columns.price")}</Th>
                <Th textAlign="right">{t("admin.columns.actions")}</Th>
              </Tr>
            </Thead>
            <Tbody>
              {rooms.map((r) => (
                <Tr key={r.number} _hover={{ bg: "gray.50" }}>
                  <Td py={3}>
                    <HStack spacing={3}>
                      <Avatar size="sm" borderRadius="md" src={r.preview !== "No Image" ? r.preview : undefined} icon={<FaBed />} bg="brand.100" color="brand.500" />
                      <Box minW={0}>
                        <Text fontWeight="semibold" noOfLines={1}>
                          №{r.number} · {r.name}
                        </Text>
                      </Box>
                    </HStack>
                  </Td>
                  <Td>
                    {ROOM_CATEGORY_IDS.includes(r.category) ? (
                      <Badge colorScheme="brand" borderRadius="full" px={2} textTransform="none">
                        {roomCategoryName(r.category)}
                      </Badge>
                    ) : (
                      <Tooltip label={t("admin.rooms.invalidCategory")} hasArrow>
                        <Badge colorScheme="orange" borderRadius="full" px={2} textTransform="none">
                          {t("admin.rooms.notSet")}
                        </Badge>
                      </Tooltip>
                    )}
                  </Td>
                  <Td isNumeric fontWeight="semibold">
                    ${Number(r.price).toFixed(2)}
                  </Td>
                  <Td>
                    <HStack spacing={1} justify="flex-end">
                      <Tooltip label={t("admin.rooms.edit")} hasArrow>
                        <IconButton size="sm" variant="ghost" icon={<FaPen />} aria-label={t("admin.rooms.editNumber", { number: r.number })} isLoading={loadingEdit === r.number} onClick={() => openEdit(r.number)} />
                      </Tooltip>
                      <Tooltip label={t("admin.hotels.openPublic")} hasArrow>
                        <IconButton as={RouterLink} to={`/hotels/${hotelId}/room/${r.number}`} target="_blank" size="sm" variant="ghost" icon={<FaExternalLinkAlt />} aria-label={t("admin.rooms.openNumber", { number: r.number })} />
                      </Tooltip>
                      <Tooltip label={t("admin.rooms.delete")} hasArrow>
                        <IconButton size="sm" variant="ghost" colorScheme="red" icon={<FaTrash />} aria-label={t("admin.rooms.deleteNumber", { number: r.number })} onClick={() => setDeleting(r)} />
                      </Tooltip>
                    </HStack>
                  </Td>
                </Tr>
              ))}
            </Tbody>
          </Table>
        )}
      </Box>

      <RoomFormModal
        isOpen={formOpen}
        onClose={() => setFormOpen(false)}
        hotelId={hotelId}
        room={editing}
        takenNumbers={rooms.map((r) => r.number)}
        onSaved={onSaved}
      />

      <ConfirmDialog
        isOpen={Boolean(deleting)}
        onClose={() => setDeleting(null)}
        onConfirm={confirmDelete}
        isLoading={deleteBusy}
        title={t("admin.rooms.deleteTitle", { number: deleting?.number })}
        confirmLabel={t("admin.rooms.delete")}
      >
        {t("admin.rooms.deleteText", { name: deleting?.name })}
      </ConfirmDialog>
    </Stack>
  );
}

export default AdminHotelRooms;
