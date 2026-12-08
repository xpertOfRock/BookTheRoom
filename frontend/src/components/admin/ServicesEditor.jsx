import { Box, Checkbox, HStack, Icon, Input, InputGroup, InputLeftAddon, SimpleGrid, Text } from "@chakra-ui/react";
import { HOTEL_SERVICE_TYPES, priceUnit, serviceInfo } from "../../constants/hotelServices";

// Same limits as HotelServiceItemValidator on the backend.
export const MAX_SERVICE_PRICE = 500;
const MAX_DESCRIPTION = 150;

export const serviceError = (s) =>
  s && (!(Number(s.price) >= 0 && Number(s.price) <= MAX_SERVICE_PRICE) ? `Price 0–${MAX_SERVICE_PRICE}` : null);

/**
 * value: { [type]: { price, description } } for the offered services.
 * The price 0 means "included in the room price".
 */
function ServicesEditor({ value, onChange }) {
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
                      aria-label={`${label}: extra charge`}
                    />
                  </InputGroup>
                  <Text fontSize="xs" color={error ? "red.500" : "gray.400"} mt={0.5}>
                    {error ?? (Number(service.price) > 0 ? `Extra, per ${priceUnit(type)}` : "Included")}
                  </Text>
                </Box>
                <Input
                  size="sm"
                  placeholder="Details (optional)"
                  maxLength={MAX_DESCRIPTION}
                  value={service.description}
                  onChange={(e) => update(type, { description: e.target.value })}
                  aria-label={`${label}: details`}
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
