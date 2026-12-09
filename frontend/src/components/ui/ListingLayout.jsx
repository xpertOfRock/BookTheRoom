import {
  Box,
  Button,
  Drawer,
  DrawerBody,
  DrawerCloseButton,
  DrawerContent,
  DrawerFooter,
  DrawerHeader,
  DrawerOverlay,
  Flex,
  Grid,
  Heading,
  HStack,
  IconButton,
  Input,
  InputGroup,
  InputLeftElement,
  InputRightElement,
  Select,
  SimpleGrid,
  Tag,
  TagCloseButton,
  TagLabel,
  Text,
  Tooltip,
  useDisclosure,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaExclamationTriangle, FaSearch, FaSlidersH, FaSortAmountDown, FaSortAmountUp, FaTimes } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import EmptyState from "./EmptyState";
import Pagination from "./Pagination";
import { PropertyCardSkeleton } from "./PropertyCard";

/**
 * Shared page layout for Hotels and Apartments:
 * header, search + sort toolbar, active filter chips, sticky filter sidebar
 * (a drawer on mobile), skeletons while loading and an empty state with "reset".
 */
function ListingLayout({
  title,
  subtitle,
  actions,
  filters,
  search,
  onSearchChange,
  searchPlaceholder,
  sortOptions,
  sortItem,
  onSortItemChange,
  sortOrder,
  onSortOrderChange,
  pageSize,
  onPageSizeChange,
  activeFilters = [],
  onResetFilters,
  loading,
  loadError,
  onRetry,
  itemCount,
  // Optional server-side paging. Without it the layout shows only the number of loaded items.
  page,
  totalPages,
  totalCount,
  onPageChange,
  emptyTitle,
  emptyDescription,
  children,
}) {
  const { t } = useTranslation();
  const filtersDrawer = useDisclosure();
  const hasActiveFilters = activeFilters.length > 0 || Boolean(search);
  const isDesc = sortOrder === "desc";

  return (
    <Box maxW="7xl" mx="auto" px={{ base: 4, md: 8 }} py={{ base: 6, md: 10 }}>
      <Flex
        mb={6}
        direction={{ base: "column", sm: "row" }}
        align={{ base: "flex-start", sm: "flex-end" }}
        justify="space-between"
        gap={4}
      >
        <Box>
          <Heading size="xl">{title}</Heading>
          {subtitle && (
            <Text color="gray.500" mt={1}>
              {subtitle}
            </Text>
          )}
        </Box>
        {actions}
      </Flex>

      <Grid templateColumns={{ base: "1fr", lg: "260px 1fr" }} gap={8} alignItems="start">
        {/* Desktop filters */}
        <Box
          display={{ base: "none", lg: "block" }}
          position="sticky"
          top="88px"
          bg="white"
          borderRadius="card"
          boxShadow="card"
          p={5}
        >
          <Flex justify="space-between" align="center" mb={4}>
            <Heading size="sm">{t("listing.filters")}</Heading>
            {hasActiveFilters && (
              <Button size="xs" variant="ghost" onClick={onResetFilters}>
                {t("listing.resetAll")}
              </Button>
            )}
          </Flex>
          {filters}
        </Box>

        <Box minW={0}>
          {/* Toolbar */}
          <Flex
            bg="white"
            borderRadius="card"
            boxShadow="card"
            p={3}
            gap={3}
            direction={{ base: "column", md: "row" }}
            align={{ md: "center" }}
          >
            <InputGroup flex="1">
              <InputLeftElement pointerEvents="none" color="gray.400">
                <FaSearch />
              </InputLeftElement>
              <Input
                value={search}
                onChange={(e) => onSearchChange(e.target.value)}
                placeholder={searchPlaceholder ?? t("listing.searchPlaceholder")}
                bg="gray.50"
                border="none"
                aria-label={t("common.search")}
              />
              {search && (
                <InputRightElement>
                  <IconButton
                    size="xs"
                    variant="ghost"
                    icon={<FaTimes />}
                    aria-label={t("listing.clearSearch")}
                    onClick={() => onSearchChange("")}
                  />
                </InputRightElement>
              )}
            </InputGroup>

            <HStack spacing={2}>
              <Button
                display={{ base: "inline-flex", lg: "none" }}
                leftIcon={<FaSlidersH />}
                variant="outline"
                onClick={filtersDrawer.onOpen}
              >
                {t("listing.filters")}{activeFilters.length > 0 ? ` (${activeFilters.length})` : ""}
              </Button>

              <Select
                value={sortItem}
                onChange={(e) => onSortItemChange(e.target.value)}
                minW="150px"
                bg="gray.50"
                border="none"
                aria-label={t("listing.sortBy")}
              >
                {sortOptions.map((o) => (
                  <option key={o.value} value={o.value}>
                    {t("listing.sortOption", { label: o.label })}
                  </option>
                ))}
              </Select>

              <Tooltip label={isDesc ? t("listing.descending") : t("listing.ascending")} hasArrow>
                <IconButton
                  variant="outline"
                  aria-label={t("listing.sortOrder", { order: isDesc ? t("listing.descending") : t("listing.ascending") })}
                  icon={isDesc ? <FaSortAmountDown /> : <FaSortAmountUp />}
                  onClick={() => onSortOrderChange(isDesc ? "asc" : "desc")}
                />
              </Tooltip>

              {onPageSizeChange && (
                // 90px clipped "12" to "1:"; on phones the control is hidden to save space.
                <Select
                  value={pageSize}
                  onChange={(e) => onPageSizeChange(parseInt(e.target.value, 10))}
                  w="96px"
                  flexShrink={0}
                  display={{ base: "none", sm: "block" }}
                  bg="gray.50"
                  border="none"
                  aria-label={t("listing.perPage")}
                >
                  {[6, 9, 12, 15].map((n) => (
                    <option key={n} value={n}>
                      {n}
                    </option>
                  ))}
                </Select>
              )}
            </HStack>
          </Flex>

          {/* Active filters */}
          {hasActiveFilters && (
            <Wrap mt={4} spacing={2} align="center">
              {search && (
                <WrapItem>
                  <Tag size="lg" borderRadius="full" variant="subtle">
                    <TagLabel>“{search}”</TagLabel>
                    <TagCloseButton onClick={() => onSearchChange("")} />
                  </Tag>
                </WrapItem>
              )}
              {activeFilters.map((f) => (
                <WrapItem key={f.key}>
                  <Tag size="lg" borderRadius="full" variant="subtle">
                    <TagLabel>{f.label}</TagLabel>
                    <TagCloseButton onClick={f.onRemove} />
                  </Tag>
                </WrapItem>
              ))}
              <WrapItem>
                <Button size="sm" variant="link" onClick={onResetFilters}>
                  {t("listing.clearAll")}
                </Button>
              </WrapItem>
            </Wrap>
          )}

          {!loading && itemCount > 0 && (
            <Text color="gray.500" fontSize="sm" mt={4}>
              {totalCount !== undefined && page && pageSize
                ? t("listing.showingRange", { from: (page - 1) * pageSize + 1, to: (page - 1) * pageSize + itemCount, count: totalCount })
                : t("listing.showing", { count: itemCount })}
            </Text>
          )}

          <Box mt={4}>
            {loading ? (
              <SimpleGrid columns={{ base: 1, sm: 2, xl: 3 }} spacing={6}>
                {Array.from({ length: 6 }, (_, i) => (
                  <PropertyCardSkeleton key={i} />
                ))}
              </SimpleGrid>
            ) : loadError ? (
              // A failed request must not look like "nothing matches your search".
              <EmptyState
                icon={FaExclamationTriangle}
                title={t("listing.loadErrorTitle")}
                description={t("listing.loadErrorText")}
                actionLabel={t("common.tryAgain")}
                onAction={onRetry}
              />
            ) : itemCount > 0 ? (
              <>
                <SimpleGrid columns={{ base: 1, sm: 2, xl: 3 }} spacing={6}>
                  {children}
                </SimpleGrid>
                {onPageChange && <Pagination page={page} totalPages={totalPages} onChange={onPageChange} />}
              </>
            ) : (
              <EmptyState
                title={emptyTitle ?? t("listing.emptyTitle")}
                description={emptyDescription ?? t("listing.emptyText")}
                actionLabel={hasActiveFilters ? t("listing.resetFilters") : undefined}
                onAction={onResetFilters}
              />
            )}
          </Box>
        </Box>
      </Grid>

      {/* Mobile filters */}
      <Drawer isOpen={filtersDrawer.isOpen} placement="left" onClose={filtersDrawer.onClose} size="xs">
        <DrawerOverlay />
        <DrawerContent>
          <DrawerCloseButton />
          <DrawerHeader>{t("listing.filters")}</DrawerHeader>
          <DrawerBody>{filters}</DrawerBody>
          <DrawerFooter gap={2}>
            <Button variant="ghost" onClick={onResetFilters}>
              {t("listing.reset")}
            </Button>
            <Button onClick={filtersDrawer.onClose}>{t("listing.showResults")}</Button>
          </DrawerFooter>
        </DrawerContent>
      </Drawer>
    </Box>
  );
}

export default ListingLayout;
