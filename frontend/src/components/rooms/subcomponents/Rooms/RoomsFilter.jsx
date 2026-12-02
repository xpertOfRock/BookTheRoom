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
import { ROOM_CATEGORIES } from "./Room";

const isoDay = (offset) => new Date(Date.now() + offset * 86400000).toISOString().split("T")[0];
const nextDay = (iso) => {
  const d = new Date(iso);
  d.setDate(d.getDate() + 1);
  return d.toISOString().split("T")[0];
};
const nightsBetween = (a, b) => Math.round((new Date(b) - new Date(a)) / 86400000);

/** Dates first (they decide availability), everything else under "More filters". */
function RoomsFilter({ filter, setFilter, onApplyFilters }) {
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
            Check-in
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
            Check-out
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
          Search
        </Button>
      </Flex>

      <Flex justify="space-between" align="center" mt={3} gap={3} wrap="wrap">
        <Text fontSize="sm" color={datesInvalid ? "red.500" : "gray.500"}>
          {datesInvalid ? "Check-out must be after check-in." : `${nights} night${nights === 1 ? "" : "s"}`}
        </Text>
        <Button
          variant="link"
          size="sm"
          onClick={more.onToggle}
          rightIcon={more.isOpen ? <FaChevronUp /> : <FaChevronDown />}
        >
          More filters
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
            Room type
          </Text>
          <Wrap spacing={2} mb={5}>
            {[...ROOM_CATEGORIES].map(([id, label]) => {
              const value = String(id);
              const active = filter.categories.includes(value);
              return (
                <WrapItem key={value}>
                  <Button size="sm" borderRadius="full" variant={active ? "solid" : "outline"} onClick={() => toggleCategory(value)} aria-pressed={active}>
                    {label}
                  </Button>
                </WrapItem>
              );
            })}
          </Wrap>

          <SimpleGrid columns={{ base: 1, md: 3 }} spacing={4}>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                Room name
              </FormLabel>
              <InputGroup>
                <InputLeftElement pointerEvents="none" color="gray.400">
                  <FaSearch />
                </InputLeftElement>
                <Input bg="white" value={filter.search || ""} onChange={(e) => set({ search: e.target.value })} placeholder="e.g. Deluxe" />
              </InputGroup>
            </FormControl>
            <FormControl isInvalid={priceInvalid}>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                Price per night, $
              </FormLabel>
              <HStack>
                <Input bg="white" type="number" min={0} placeholder="Min" value={filter.minPrice ?? ""} onChange={(e) => set({ minPrice: e.target.value })} />
                <Text color="gray.400">–</Text>
                <Input bg="white" type="number" min={0} placeholder="Max" value={filter.maxPrice ?? ""} onChange={(e) => set({ maxPrice: e.target.value })} />
              </HStack>
              <FormErrorMessage>Max price is lower than min price.</FormErrorMessage>
            </FormControl>
            <FormControl>
              <FormLabel fontSize="xs" textTransform="uppercase" color="gray.500" mb={1}>
                Sort by
              </FormLabel>
              <Select
                bg="white"
                value={`${filter.sortItem || "name"}:${filter.sortOrder || "asc"}`}
                onChange={(e) => {
                  const [sortItem, sortOrder] = e.target.value.split(":");
                  set({ sortItem, sortOrder });
                }}
              >
                <option value="price:asc">Price: low to high</option>
                <option value="price:desc">Price: high to low</option>
                <option value="name:asc">Name</option>
                <option value="number:asc">Room number</option>
              </Select>
            </FormControl>
          </SimpleGrid>
        </Box>
      </Collapse>
    </Box>
  );
}

export default RoomsFilter;
