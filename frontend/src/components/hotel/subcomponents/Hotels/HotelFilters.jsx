import {
  Box,
  Button,
  Divider,
  Heading,
  HStack,
  Icon,
  Stack,
  Wrap,
  WrapItem,
} from "@chakra-ui/react";
import { FaStar } from "react-icons/fa";
import { useTranslation } from "react-i18next";
import CountryFilter from "../../../ui/CountryFilter";
import ServicesFilter from "../../../ui/ServicesFilter";

const RATINGS = [5, 4, 3, 2, 1];

function HotelFilters({ filter, setFilter, countries }) {
  const { t } = useTranslation();

  const toggleRating = (rating) => {
    const ratings = filter.ratings.includes(rating)
      ? filter.ratings.filter((r) => r !== rating)
      : [...filter.ratings, rating];
    setFilter({ ...filter, ratings });
  };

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

      <ServicesFilter
        title={t("hotels.facilities")}
        hint={t("hotels.facilitiesHint")}
        value={filter.services}
        onChange={(services) => setFilter({ ...filter, services })}
      />
    </Stack>
  );
}

export default HotelFilters;
