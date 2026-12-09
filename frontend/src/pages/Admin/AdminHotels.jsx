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
import { useTranslation } from "react-i18next";
import { localizeAddress } from "../../i18n/names";
import useAdminData from "./useAdminData";
import HotelFormModal from "../../components/admin/HotelFormModal";
import ConfirmDialog from "../../components/admin/ConfirmDialog";
import EmptyState from "../../components/ui/EmptyState";
import { StarRating } from "../../components/ui/PropertyCard";
import { adminDeleteHotel, adminGetHotel } from "../../services/admin";

function AdminHotels() {
  const { t } = useTranslation();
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
    `${h.name} ${h.address} ${localizeAddress(h.address)}`.toLowerCase().includes(search.trim().toLowerCase())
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
      toast({ title: t("admin.hotels.openFailed"), description: result.message, status: "error" });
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
      toast({ title: t("admin.hotels.deleteFailed"), description: result.message, status: "error" });
      return;
    }
    toast({ title: t("admin.deleted", { name: deleting.name }), status: "success", duration: 3000 });
    setDeleting(null);
    reload();
  };

  return (
    <Stack spacing={6}>
      <Flex justify="space-between" align={{ base: "flex-start", sm: "center" }} direction={{ base: "column", sm: "row" }} gap={3}>
        <Box>
          <Heading size="lg">{t("admin.nav.hotels")}</Heading>
          <Text color="gray.500">{t("admin.hotels.subtitle")}</Text>
        </Box>
        <Button leftIcon={<FaPlus />} colorScheme="accent" onClick={openCreate}>
          {t("admin.hotels.add")}
        </Button>
      </Flex>

      <InputGroup maxW={{ md: "sm" }}>
        <InputLeftElement pointerEvents="none" color="gray.400">
          <FaSearch />
        </InputLeftElement>
        <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder={t("admin.hotels.search")} bg="white" />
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
              title={search ? t("hotels.empty") : t("admin.hotels.none")}
              description={search ? undefined : t("admin.hotels.noneText")}
              actionLabel={search ? t("listing.clearSearch") : t("admin.hotels.add")}
              onAction={search ? () => setSearch("") : openCreate}
            />
          </Box>
        ) : (
          <Table size="sm" variant="simple">
            <Thead>
              <Tr>
                <Th py={4}>{t("admin.hotels.columns.hotel")}</Th>
                <Th>{t("hotels.location")}</Th>
                <Th>{t("admin.hotels.columns.class")}</Th>
                <Th isNumeric>{t("admin.overview.rooms")}</Th>
                <Th textAlign="right">{t("admin.columns.actions")}</Th>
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
                      {localizeAddress(h.address)}
                    </Td>
                    <Td>
                      <StarRating value={h.rating} />
                    </Td>
                    <Td isNumeric>
                      {count > 0 ? count : <Badge colorScheme="orange">{t("admin.hotels.noRoomsBadge")}</Badge>}
                    </Td>
                    <Td>
                      <HStack spacing={1} justify="flex-end">
                        <Button as={RouterLink} to={`/admin/hotels/${h.id}/rooms`} size="sm" variant="outline" leftIcon={<FaBed />}>
                          {t("admin.overview.rooms")}
                        </Button>
                        <Tooltip label={t("admin.hotels.edit")} hasArrow>
                          <IconButton size="sm" variant="ghost" icon={<FaPen />} aria-label={t("admin.editName", { name: h.name })} isLoading={loadingEditId === h.id} onClick={() => openEdit(h.id)} />
                        </Tooltip>
                        <Tooltip label={t("admin.hotels.openPublic")} hasArrow>
                          <IconButton as={RouterLink} to={`/hotels/${h.id}`} target="_blank" size="sm" variant="ghost" icon={<FaExternalLinkAlt />} aria-label={t("admin.openName", { name: h.name })} />
                        </Tooltip>
                        <Tooltip label={t("admin.hotels.delete")} hasArrow>
                          <IconButton size="sm" variant="ghost" colorScheme="red" icon={<FaTrash />} aria-label={t("admin.deleteName", { name: h.name })} onClick={() => setDeleting({ ...h, roomCount: count })} />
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
        title={t("apartments.deleteTitle", { title: deleting?.name })}
        confirmLabel={t("admin.hotels.delete")}
      >
        {deleting?.roomCount ? t("admin.hotels.deleteTextRooms", { count: deleting.roomCount }) : t("admin.hotels.deleteText")}
      </ConfirmDialog>
    </Stack>
  );
}

export default AdminHotels;
