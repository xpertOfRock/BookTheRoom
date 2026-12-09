import { useState } from "react";
import { Box, Button, Checkbox, CheckboxGroup, Heading, HStack, Icon, Stack, Text } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import { HOTEL_SERVICE_TYPES, serviceInfo } from "../../constants/hotelServices";

const COLLAPSED = 6;

/**
 * Checkboxes "has all of these": hotel facilities or apartment amenities (the same list).
 * Only the first few are shown until "Show all"; ticked ones stay visible when the list is collapsed.
 */
function ServicesFilter({ title, hint, value, onChange }) {
  const { t } = useTranslation();
  const [showAll, setShowAll] = useState(false);

  const visible = showAll
    ? HOTEL_SERVICE_TYPES
    : HOTEL_SERVICE_TYPES.filter((type, i) => i < COLLAPSED || value.includes(type));

  return (
    <Box>
      <Heading size="xs" textTransform="uppercase" color="gray.500" letterSpacing="wider" mb={1}>
        {title}
      </Heading>
      <Text fontSize="xs" color="gray.400" mb={3}>
        {hint}
      </Text>
      <CheckboxGroup value={value} onChange={onChange}>
        <Stack spacing={2}>
          {visible.map((type) => {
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
      {HOTEL_SERVICE_TYPES.length > COLLAPSED && (
        <Button size="xs" variant="link" mt={3} onClick={() => setShowAll((v) => !v)}>
          {showAll ? t("listing.showLess") : t("listing.showAll", { count: HOTEL_SERVICE_TYPES.length })}
        </Button>
      )}
    </Box>
  );
}

export default ServicesFilter;
