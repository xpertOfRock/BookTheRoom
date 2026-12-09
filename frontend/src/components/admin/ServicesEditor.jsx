import { Box, Checkbox, HStack, Icon, Input, InputGroup, InputLeftAddon, SimpleGrid, Text } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import { HOTEL_SERVICE_TYPES, priceUnit, serviceInfo } from "../../constants/hotelServices";
import i18n from "../../i18n";

// Same limits as HotelServiceItemValidator on the backend.
export const MAX_SERVICE_PRICE = 500;
const MAX_DESCRIPTION = 150;

export const serviceError = (s) =>
  s && (!(Number(s.price) >= 0 && Number(s.price) <= MAX_SERVICE_PRICE) ? i18n.t("admin.services.priceRange", { max: MAX_SERVICE_PRICE }) : null);

/**
 * value: { [type]: { price, description } } for the offered services.
 * The price 0 means "included in the room price".
 */
function ServicesEditor({ value, onChange }) {
  const { t } = useTranslation();
  const toggle = (type, on) => {
    const next = { ...value };
    if (on) next[type] = { price: 0, description: "" };
    else delete next[type];
    onChange(next);
  };

  const update = (type, patch) => onChange({ ...value, [type]: { ...value[type], ...patch } });

  return (
    <SimpleGrid columns={{ base: 1, md: 2 }} spacing={3}>
      {HOTEL_SERVICE_TYPES.map((type) => {
        const { label, icon } = serviceInfo(type);
        const service = value[type];
        const error = serviceError(service);
        return (
          <Box key={type} borderWidth="1px" borderColor={service ? "brand.200" : "gray.100"} borderRadius="md" p={2}>
            <Checkbox isChecked={Boolean(service)} onChange={(e) => toggle(type, e.target.checked)}>
              <HStack spacing={2}>
                <Icon as={icon} color="gray.500" boxSize={3.5} />
                <Text fontSize="sm">{label}</Text>
              </HStack>
            </Checkbox>
            {service && (
              <HStack mt={2} spacing={2} align="start">
                <Box w="120px" flexShrink={0}>
                  <InputGroup size="sm">
                    <InputLeftAddon>$</InputLeftAddon>
                    <Input
                      type="number"
                      min={0}
                      max={MAX_SERVICE_PRICE}
                      step="0.01"
                      value={service.price}
                      onChange={(e) => update(type, { price: e.target.value })}
                      isInvalid={Boolean(error)}
                      aria-label={t("admin.services.chargeLabel", { label })}
                    />
                  </InputGroup>
                  <Text fontSize="xs" color={error ? "red.500" : "gray.400"} mt={0.5}>
                    {error ?? (Number(service.price) > 0 ? t("admin.services.extraPer", { unit: priceUnit(type) }) : t("services.included"))}
                  </Text>
                </Box>
                <Input
                  size="sm"
                  placeholder={t("admin.services.details")}
                  maxLength={MAX_DESCRIPTION}
                  value={service.description}
                  onChange={(e) => update(type, { description: e.target.value })}
                  aria-label={t("admin.services.detailsLabel", { label })}
                />
              </HStack>
            )}
          </Box>
        );
      })}
    </SimpleGrid>
  );
}

export default ServicesEditor;
