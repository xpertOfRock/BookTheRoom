import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Flex, SimpleGrid } from "@chakra-ui/react";
import { FaHome, FaPlus } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import ApartmentCard from "../apartment/ApartmentCard";
import EmptyState from "../ui/EmptyState";
import { PropertyCardSkeleton } from "../ui/PropertyCard";
import { ProfilePager, ProfileToolbar } from "./ProfileListControls";

// Values must match the backend sort keys.
const SORT_OPTIONS = [
  { value: "id", label: "hotels.sort.newest" },
  { value: "title", label: "apartments.sort.title" },
  { value: "price", label: "apartments.sort.price" },
];

function UserApartments({ aptFilter, setAptFilter, apartments, loading }) {
  const { t } = useTranslation();
  return (
  <Box>
    <Flex gap={3} align={{ sm: "flex-start" }} direction={{ base: "column", sm: "row" }}>
      <Box flex="1">
        <ProfileToolbar
          filter={aptFilter}
          setFilter={setAptFilter}
          sortOptions={SORT_OPTIONS.map((o) => ({ ...o, label: t(o.label) }))}
          searchPlaceholder={t("profile.apartments.search")}
        />
      </Box>
      <Button as={RouterLink} to="/apartments/create" size="sm" leftIcon={<FaPlus />} colorScheme="accent">
        {t("profile.apartments.add")}
      </Button>
    </Flex>

    {loading ? (
      <SimpleGrid columns={{ base: 1, md: 2 }} spacing={4}>
        {[0, 1].map((i) => (
          <PropertyCardSkeleton key={i} />
        ))}
      </SimpleGrid>
    ) : apartments.length === 0 ? (
      aptFilter.search ? (
        <EmptyState
          title={t("apartments.empty")}
          actionLabel={t("listing.clearSearch")}
          onAction={() => setAptFilter((f) => ({ ...f, search: "", page: 1 }))}
        />
      ) : (
        <EmptyState
          icon={FaHome}
          title={t("profile.apartments.none")}
          description={t("profile.apartments.noneText")}
          actionLabel={t("nav.listApartment")}
          actionTo="/apartments/create"
        />
      )
    ) : (
      <SimpleGrid columns={{ base: 1, md: 2 }} spacing={4}>
        {apartments.map((apt) => (
          <ApartmentCard
            key={apt.id}
            id={apt.id}
            name={apt.title}
            address={apt.address}
            preview={apt.preview}
            userScore={apt.userScore}
            createdAt={apt.createdAt}
            price={apt.price}
          />
        ))}
      </SimpleGrid>
    )}

    {!loading && <ProfilePager filter={aptFilter} setFilter={setAptFilter} itemCount={apartments.length} />}
  </Box>
  );
}

export default UserApartments;
