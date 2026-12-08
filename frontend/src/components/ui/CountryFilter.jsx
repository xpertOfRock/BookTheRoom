import { useState } from "react";
import { Box, Button, Checkbox, CheckboxGroup, Heading, Input, Stack, Text } from "@chakra-ui/react";
import { COUNTRIES } from "../../constants/countries";

const COLLAPSED_COUNT = 6;

// Country checkboxes with a quick search and "show more" instead of a long scroll box.
// options: the countries to offer. By default all supported ones; the hotel list passes the countries that have hotels.
function CountryFilter({ value, onChange, options = COUNTRIES }) {
  const [query, setQuery] = useState("");
  const [expanded, setExpanded] = useState(false);

  const matching = options.filter((c) => c.toLowerCase().includes(query.toLowerCase()));
  // Selected countries stay visible even when the list is collapsed.
  const visible = expanded || query
    ? matching
    : [...new Set([...value, ...matching.slice(0, COLLAPSED_COUNT)])];

  return (
    <Box>
      <Heading size="xs" textTransform="uppercase" color="gray.500" letterSpacing="wider" mb={3}>
        Country
      </Heading>
      <Input
        size="sm"
        placeholder="Find a country"
        value={query}
        onChange={(e) => setQuery(e.target.value)}
        mb={3}
        borderRadius="md"
      />
      <CheckboxGroup value={value} onChange={onChange}>
        <Stack spacing={2}>
          {visible.map((country) => (
            <Checkbox key={country} value={country}>
              <Text fontSize="sm">{country}</Text>
            </Checkbox>
          ))}
          {visible.length === 0 && (
            <Text fontSize="sm" color="gray.400">
              No matches
            </Text>
          )}
        </Stack>
      </CheckboxGroup>
      {!query && matching.length > COLLAPSED_COUNT && (
        <Button size="xs" variant="link" mt={3} onClick={() => setExpanded((v) => !v)}>
          {expanded ? "Show less" : `Show all ${matching.length}`}
        </Button>
      )}
    </Box>
  );
}

export default CountryFilter;
