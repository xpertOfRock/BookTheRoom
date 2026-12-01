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
import CountryFilter from "../ui/CountryFilter";

function ApartmentFilter({ filter, setFilter }) {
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
          Price per night, $
        </Heading>
        <HStack spacing={2}>
          <NumberInput size="sm" min={0} value={filter.minPrice ?? ""} onChange={setPrice("minPrice")}>
            <NumberInputField placeholder="Min" borderRadius="md" />
          </NumberInput>
          <Text color="gray.400">–</Text>
          <NumberInput
            size="sm"
            min={0}
            value={filter.maxPrice ?? ""}
            onChange={setPrice("maxPrice")}
            isInvalid={invalidRange}
          >
            <NumberInputField placeholder="Max" borderRadius="md" />
          </NumberInput>
        </HStack>
        {invalidRange && (
          <Text color="red.500" fontSize="xs" mt={2}>
            Max price is lower than min price.
          </Text>
        )}
      </Box>
    </Stack>
  );
}

export default ApartmentFilter;
