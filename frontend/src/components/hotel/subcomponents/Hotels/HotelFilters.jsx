import { useState } from "react";
import {
  Box,
  Button,
  Checkbox,
  CheckboxGroup,
  Divider,
  Heading,
  HStack,
  Icon,
  Stack,
  Text,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaStar } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import CountryFilter from "../../../ui/CountryFilter";
import { HOTEL_SERVICE_TYPES, serviceInfo } from "../../../../constants/hotelServices";

const RATINGS = [5, 4, 3, 2, 1];
const COLLAPSED_SERVICES = 6;

function HotelFilters({ filter, setFilter, countries }) {
  const { t } = useTranslation();
  const [allServices, setAllServices] = useState(false);

  const toggleRating = (rating) => {
    const ratings = filter.ratings.includes(rating)
      ? filter.ratings.filter((r) => r !== rating)
      : [...filter.ratings, rating];
    setFilter({ ...filter, ratings });
  };

  // Chosen services stay visible when the list is collapsed.
  const visibleServices = allServices
    ? HOTEL_SERVICE_TYPES
    : HOTEL_SERVICE_TYPES.filter((type, i) => i < COLLAPSED_SERVICES || filter.services.includes(type));

  return (
    <Stack spacing={6} divider={<Divider />}>
      <CountryFilter
        value={filter.countries}
        onChange={(selected) => setFilter({ ...filter, countries: selected })}
        options={countries}
      />

      <Box>
        <Heading size="xs" textTransform="uppercase" color="gray.500" letterSpacing="wider" mb={3}>
          {t("hotels.sort.class")}
        </Heading>
        <Wrap spacing={2}>
          {RATINGS.map((rating) => {
            const active = filter.ratings.includes(rating);
            return (
              <WrapItem key={rating}>
                <Button
                  size="sm"
                  variant={active ? "solid" : "outline"}
                  onClick={() => toggleRating(rating)}
                  aria-pressed={active}
                >
                  <HStack spacing={1}>
                    <span>{rating}</span>
                    <Icon as={FaStar} color={active ? "white" : "accent.400"} />
                  </HStack>
                </Button>
              </WrapItem>
            );
          })}
        </Wrap>
      </Box>

      <Box>
        <Heading size="xs" textTransform="uppercase" color="gray.500" letterSpacing="wider" mb={1}>
          {t("hotels.facilities")}
        </Heading>
        <Text fontSize="xs" color="gray.400" mb={3}>
          {t("hotels.facilitiesHint")}
        </Text>
        <CheckboxGroup value={filter.services} onChange={(services) => setFilter({ ...filter, services })}>
          <Stack spacing={2}>
            {visibleServices.map((type) => {
              const { label, icon } = serviceInfo(type);
              return (
                <Checkbox key={type} value={type}>
                  <HStack spacing={2}>
                    <Icon as={icon} color="gray.500" boxSize={3.5} />
                    <Text fontSize="sm">{label}</Text>
                  </HStack>
                </Checkbox>
              );
            })}
          </Stack>
        </CheckboxGroup>
        {HOTEL_SERVICE_TYPES.length > COLLAPSED_SERVICES && (
          <Button size="xs" variant="link" mt={3} onClick={() => setAllServices((v) => !v)}>
            {allServices ? t("listing.showLess") : t("listing.showAll", { count: HOTEL_SERVICE_TYPES.length })}
          </Button>
        )}
      </Box>
    </Stack>
  );
}

export default HotelFilters;
