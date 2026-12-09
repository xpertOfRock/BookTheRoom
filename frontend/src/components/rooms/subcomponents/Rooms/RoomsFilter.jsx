import { useEffect } from "react";
import {
  Badge,
  Box,
  Button,
  Collapse,
  Flex,
  FormControl,
  FormErrorMessage,
  FormLabel,
  HStack,
  Input,
  InputGroup,
  InputLeftElement,
  Select,
  SimpleGrid,
  Text,
  useDisclosure,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaChevronDown, FaChevronUp, FaSearch } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import { ROOM_CATEGORY_IDS, roomCategoryName } from "../../../../i18n/names";

const isoDay = (offset) => new Date(Date.now() + offset * 86400000).toISOString().split("T")[0];
const nextDay = (iso) => {
  const d = new Date(iso);
  d.setDate(d.getDate() + 1);
  return d.toISOString().split("T")[0];
};
const nightsBetween = (a, b) => Math.round((new Date(b) - new Date(a)) / 86400000);

/** Dates first (they decide availability), everything else under "More filters". */
function RoomsFilter({ filter, setFilter, onApplyFilters }) {
  const { t } = useTranslation();
  const more = useDisclosure();

  // Default dates: tomorrow → the day after.
  useEffect(() => {
    if (!filter.checkIn || !filter.checkOut) {
      setFilter((prev) => ({ ...prev, checkIn: prev.checkIn || isoDay(1), checkOut: prev.checkOut || isoDay(2) }));
    }
  }, [filter.checkIn, filter.checkOut, setFilter]);

  const set = (patch) => setFilter((prev) => ({ ...prev, ...patch }));

  const nights = filter.checkIn && filter.checkOut ? nightsBetween(filter.checkIn, filter.checkOut) : 0;
  const datesInvalid = nights <= 0;
  const minPrice = filter.minPrice === "" || filter.minPrice == null ? null : Number(filter.minPrice);
  const maxPrice = filter.maxPrice === "" || filter.maxPrice == null ? null : Number(filter.maxPrice);
  const priceInvalid = minPrice !== null && maxPrice !== null && maxPrice < minPrice;
  const extraFilters = (filter.categories?.length ?? 0) + (filter.search ? 1 : 0) + (minPrice ? 1 : 0) + (maxPrice ? 1 : 0);

  const toggleCategory = (id) =>
    set({
      categories: filter.categories.includes(id)
        ? filter.categories.filter((c) => c !== id)
        : [...filter.categories, id],
    });

  const apply = (e) => {
    e?.preventDefault();
    if (!datesInvalid && !priceInvalid) onApplyFilters();
  };

  return (
    <Box as="form" onSubmit={apply} bg="gray.50" p={{ base: 4, md: 5 }} borderRadius="xl">
      <Flex gap={3} direction={{ base: "column", md: "row" }} align={{ md: "flex-end" }}>
        <FormControl isInvalid={datesInvalid}>
          <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
            {t("rooms.checkIn")}
          </FormLabel>
          <Input
            type="date"
            bg="white"
            value={filter.checkIn || ""}
            min={isoDay(1)}
            onChange={(e) => {
              const checkIn = e.target.value;
              set(checkIn >= filter.checkOut ? { checkIn, checkOut: nextDay(checkIn) } : { checkIn });
            }}
          />
        </FormControl>
        <FormControl isInvalid={datesInvalid}>
          <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
            {t("rooms.checkOut")}
          </FormLabel>
          <Input
            type="date"
            bg="white"
            value={filter.checkOut || ""}
            min={filter.checkIn ? nextDay(filter.checkIn) : isoDay(2)}
            onChange={(e) => set({ checkOut: e.target.value })}
          />
        </FormControl>
        <Button type="submit" px={8} flexShrink={0} leftIcon={<FaSearch />} isDisabled={datesInvalid || priceInvalid}>
          {t("common.search")}
        </Button>
      </Flex>

      <Flex justify="space-between" align="center" mt={3} gap={3} wrap="wrap">
        <Text fontSize="sm" color={datesInvalid ? "red.500" : "gray.500"}>
          {datesInvalid ? t("rooms.datesInvalid") : t("rooms.nights", { count: nights })}
        </Text>
        <Button
          variant="link"
          size="sm"
          onClick={more.onToggle}
          rightIcon={more.isOpen ? <FaChevronUp /> : <FaChevronDown />}
        >
          {t("rooms.moreFilters")}
          {extraFilters > 0 && (
            <Badge ml={2} colorScheme="brand" borderRadius="full">
              {extraFilters}
            </Badge>
          )}
        </Button>
      </Flex>

      <Collapse in={more.isOpen} animateOpacity>
        <Box pt={5}>
          <Text fontSize="xs" textTransform="uppercase" color="gray.500" mb={2}>
            {t("rooms.type")}
          </Text>
          <Wrap spacing={2} mb={5}>
            {ROOM_CATEGORY_IDS.map((id) => {
              const value = String(id);
              const active = filter.categories.includes(value);
              return (
                <WrapItem key={value}>
                  <Button size="sm" borderRadius="full" variant={active ? "solid" : "outline"} onClick={() => toggleCategory(value)} aria-pressed={active}>
                    {roomCategoryName(id)}
                  </Button>
                </WrapItem>
              );
            })}
          </Wrap>

          <SimpleGrid columns={{ base: 1, md: 3 }} spacing={4}>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                {t("rooms.name")}
              </FormLabel>
              <InputGroup>
                <InputLeftElement pointerEvents="none" color="gray.400">
                  <FaSearch />
                </InputLeftElement>
                <Input bg="white" value={filter.search || ""} onChange={(e) => set({ search: e.target.value })} placeholder={t("rooms.namePlaceholder")} />
              </InputGroup>
            </FormControl>
            <FormControl isInvalid={priceInvalid}>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                {t("rooms.pricePerNight")}
              </FormLabel>
              <HStack>
                <Input bg="white" type="number" min={0} placeholder={t("rooms.min")} value={filter.minPrice ?? ""} onChange={(e) => set({ minPrice: e.target.value })} />
                <Text color="gray.400">–</Text>
                <Input bg="white" type="number" min={0} placeholder={t("rooms.max")} value={filter.maxPrice ?? ""} onChange={(e) => set({ maxPrice: e.target.value })} />
              </HStack>
              <FormErrorMessage>{t("rooms.priceInvalid")}</FormErrorMessage>
            </FormControl>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                {t("listing.sortBy")}
              </FormLabel>
              <Select
                bg="white"
                value={`${filter.sortItem || "name"}:${filter.sortOrder || "asc"}`}
                onChange={(e) => {
                  const [sortItem, sortOrder] = e.target.value.split(":");
                  set({ sortItem, sortOrder });
                }}
              >
                <option value="price:asc">{t("rooms.sort.priceAsc")}</option>
                <option value="price:desc">{t("rooms.sort.priceDesc")}</option>
                <option value="name:asc">{t("rooms.sort.name")}</option>
                <option value="number:asc">{t("rooms.sort.number")}</option>
              </Select>
            </FormControl>
          </SimpleGrid>
        </Box>
      </Collapse>
    </Box>
  );
}

export default RoomsFilter;
