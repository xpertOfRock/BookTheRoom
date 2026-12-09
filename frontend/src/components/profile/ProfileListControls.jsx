import { useEffect, useState } from "react";
import {
  Button,
  Flex,
  HStack,
  IconButton,
  Input,
  InputGroup,
  InputLeftElement,
  Select,
  Text,
  Tooltip,
} from "@chakra-ui/react";
import { FaChevronLeft, FaChevronRight, FaSearch, FaSortAmountDown, FaSortAmountUp } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import useDebounce from "../../hooks/useDebounce";

/** Search + sort toolbar used by every profile tab. Search is debounced. */
export function ProfileToolbar({ filter, setFilter, sortOptions, searchPlaceholder }) {
  const { t } = useTranslation();
  const [search, setSearch] = useState(filter.search ?? "");
  const debounced = useDebounce(search);

  useEffect(() => {
    if (debounced !== (filter.search ?? "")) {
      setFilter((f) => ({ ...f, search: debounced, page: 1 }));
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [debounced]);

  const isDesc = filter.sortOrder !== "asc";

  return (
    <Flex gap={2} direction={{ base: "column", sm: "row" }} mb={4}>
      <InputGroup size="sm" flex="1">
        <InputLeftElement pointerEvents="none" color="gray.400">
          <FaSearch />
        </InputLeftElement>
        <Input
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder={searchPlaceholder ?? t("common.search")}
          borderRadius="md"
          bg="gray.50"
          aria-label={t("common.search")}
        />
      </InputGroup>
      <HStack spacing={2}>
        <Select
          size="sm"
          borderRadius="md"
          bg="gray.50"
          value={filter.sortItem}
          onChange={(e) => setFilter((f) => ({ ...f, sortItem: e.target.value, page: 1 }))}
          aria-label={t("listing.sortBy")}
        >
          {sortOptions.map((o) => (
            <option key={o.value} value={o.value}>
              {t("listing.sortOption", { label: o.label })}
            </option>
          ))}
        </Select>
        <Tooltip label={isDesc ? t("profile.newestFirst") : t("profile.oldestFirst")} hasArrow>
          <IconButton
            size="sm"
            variant="outline"
            aria-label={t("profile.toggleOrder")}
            icon={isDesc ? <FaSortAmountDown /> : <FaSortAmountUp />}
            onClick={() => setFilter((f) => ({ ...f, sortOrder: isDesc ? "asc" : "desc", page: 1 }))}
          />
        </Tooltip>
      </HStack>
    </Flex>
  );
}

/**
 * Prev / next pager. The API does not return a total count, so "next" is available
 * only when the current page is full (the old "Next" button led to empty pages).
 */
export function ProfilePager({ filter, setFilter, itemCount }) {
  const { t } = useTranslation();
  const hasPrev = filter.page > 1;
  const hasNext = itemCount >= filter.itemsCount;

  if (!hasPrev && !hasNext) return null;

  return (
    <Flex justify="space-between" align="center" mt={4}>
      <Button
        size="sm"
        variant="ghost"
        leftIcon={<FaChevronLeft />}
        isDisabled={!hasPrev}
        onClick={() => setFilter((f) => ({ ...f, page: f.page - 1 }))}
      >
        {t("profile.previous")}
      </Button>
      <Text fontSize="sm" color="gray.500">
        {t("profile.page", { page: filter.page })}
      </Text>
      <Button
        size="sm"
        variant="ghost"
        rightIcon={<FaChevronRight />}
        isDisabled={!hasNext}
        onClick={() => setFilter((f) => ({ ...f, page: f.page + 1 }))}
      >
        {t("profile.next")}
      </Button>
    </Flex>
  );
}
