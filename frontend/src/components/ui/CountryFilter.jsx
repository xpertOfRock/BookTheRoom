import { useState } from "react";
import { Box, Button, Checkbox, CheckboxGroup, Heading, Input, Stack, Text } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import { COUNTRIES } from "../../constants/countries";
import { countryName } from "../../i18n/names";

const COLLAPSED_COUNT = 6;

// Country checkboxes with a quick search and "show more" instead of a long scroll box.
// options: the countries to offer. By default all supported ones; the hotel list passes the countries that have hotels.
function CountryFilter({ value, onChange, options = COUNTRIES }) {
  const { t } = useTranslation();
  const [query, setQuery] = useState("");
  const [expanded, setExpanded] = useState(false);

  // Both the English and the shown name match: "Укр" and "Ukr" find Ukraine.
  const q = query.toLowerCase();
  const matching = options.filter((c) => c.toLowerCase().includes(q) || countryName(c).toLowerCase().includes(q));
  // Selected countries stay visible even when the list is collapsed.
  const visible = expanded || query
    ? matching
    : [...new Set([...value, ...matching.slice(0, COLLAPSED_COUNT)])];

  return (
    <Box>
      <Heading size="xs" textTransform="uppercase" color="gray.500" letterSpacing="wider" mb={3}>
        {t("listing.country")}
      </Heading>
      <Input
        size="sm"
        placeholder={t("listing.findCountry")}
        value={query}
        onChange={(e) => setQuery(e.target.value)}
        mb={3}
        borderRadius="md"
      />
      <CheckboxGroup value={value} onChange={onChange}>
        <Stack spacing={2}>
          {visible.map((country) => (
            <Checkbox key={country} value={country}>
              <Text fontSize="sm">{countryName(country)}</Text>
            </Checkbox>
          ))}
          {visible.length === 0 && (
            <Text fontSize="sm" color="gray.400">
              {t("listing.noMatches")}
            </Text>
          )}
        </Stack>
      </CheckboxGroup>
      {!query && matching.length > COLLAPSED_COUNT && (
        <Button size="xs" variant="link" mt={3} onClick={() => setExpanded((v) => !v)}>
          {expanded ? t("listing.showLess") : t("listing.showAll", { count: matching.length })}
        </Button>
      )}
    </Box>
  );
}

export default CountryFilter;
