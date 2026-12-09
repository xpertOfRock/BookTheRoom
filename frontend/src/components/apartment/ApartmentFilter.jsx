import {
  Box,
  Divider,
  Heading,
  HStack,
  NumberInput,
  NumberInputField,
  Stack,
  Text,
} from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import CountryFilter from "../ui/CountryFilter";
import ServicesFilter from "../ui/ServicesFilter";

function ApartmentFilter({ filter, setFilter }) {
  const { t } = useTranslation();
  const setPrice = (key) => (valueAsString) => {
    setFilter({ ...filter, [key]: valueAsString === "" ? undefined : parseFloat(valueAsString) });
  };

  const invalidRange =
    filter.minPrice !== undefined && filter.maxPrice !== undefined && filter.maxPrice < filter.minPrice;

  return (
    <Stack spacing={6} divider={<Divider />}>
      <CountryFilter
        value={filter.countries}
        onChange={(countries) => setFilter({ ...filter, countries })}
      />

      <Box>
        <Heading size="xs" textTransform="uppercase" color="gray.500" letterSpacing="wider" mb={3}>
          {t("rooms.pricePerNight")}
        </Heading>
        <HStack spacing={2}>
          <NumberInput size="sm" min={0} value={filter.minPrice ?? ""} onChange={setPrice("minPrice")}>
            <NumberInputField placeholder={t("rooms.min")} borderRadius="md" />
          </NumberInput>
          <Text color="gray.400">–</Text>
          <NumberInput
            size="sm"
            min={0}
            value={filter.maxPrice ?? ""}
            onChange={setPrice("maxPrice")}
            isInvalid={invalidRange}
          >
            <NumberInputField placeholder={t("rooms.max")} borderRadius="md" />
          </NumberInput>
        </HStack>
        {invalidRange && (
          <Text color="red.500" fontSize="xs" mt={2}>
            {t("rooms.priceInvalid")}
          </Text>
        )}
      </Box>

      <ServicesFilter
        title={t("apartments.amenities")}
        hint={t("apartments.amenitiesHint")}
        value={filter.amenities}
        onChange={(amenities) => setFilter({ ...filter, amenities })}
      />
    </Stack>
  );
}

export default ApartmentFilter;
