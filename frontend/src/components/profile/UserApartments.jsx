import { Link as RouterLink } from "react-router-dom";
import { Box, Button, Flex, SimpleGrid } from "@chakra-ui/react";
import { FaHome, FaPlus } from "react-icons/fa";
import ApartmentCard from "../apartment/ApartmentCard";
import EmptyState from "../ui/EmptyState";
import { PropertyCardSkeleton } from "../ui/PropertyCard";
import { ProfilePager, ProfileToolbar } from "./ProfileListControls";

// Values must match the backend sort keys.
const SORT_OPTIONS = [
  { value: "id", label: "Newest" },
  { value: "title", label: "Title" },
  { value: "price", label: "Price" },
];

const UserApartments = ({ aptFilter, setAptFilter, apartments, loading }) => (
  <Box>
    <Flex gap={3} align={{ sm: "flex-start" }} direction={{ base: "column", sm: "row" }}>
      <Box flex="1">
        <ProfileToolbar
          filter={aptFilter}
          setFilter={setAptFilter}
          sortOptions={SORT_OPTIONS}
          searchPlaceholder="Title, city or country"
        />
      </Box>
      <Button as={RouterLink} to="/apartments/create" size="sm" leftIcon={<FaPlus />} colorScheme="accent">
        Add apartment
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
          title="No apartments match your search"
          actionLabel="Clear search"
          onAction={() => setAptFilter((f) => ({ ...f, search: "", page: 1 }))}
        />
      ) : (
        <EmptyState
          icon={FaHome}
          title="You haven’t listed any apartments"
          description="List your apartment for free and chat with guests right on BookTheRoom."
          actionLabel="List an apartment"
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

export default UserApartments;
