import { Box, Heading, HStack, Icon, SimpleGrid, Text, Tooltip } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import { formatServicePrice, serviceInfo } from "../../../../constants/hotelServices";

// Facilities of a hotel: included in the price or for a small extra charge.
function HotelFacilities({ services = [] }) {
  const { t } = useTranslation();
  if (services.length === 0) return null;

  return (
    <Box>
      <Heading size="sm" mb={3}>{t("hotels.facilities")}</Heading>
      <SimpleGrid columns={{ base: 1, sm: 2 }} spacingX={6} spacingY={2}>
        {services.map(({ type, price, description }) => {
          const { label, icon } = serviceInfo(type);
          const paid = Number(price) > 0;
          return (
            <Tooltip key={type} label={description} isDisabled={!description} hasArrow placement="top-start">
              <HStack spacing={2} justify="space-between">
                <HStack spacing={2} minW={0}>
                  <Icon as={icon} color="brand.500" flexShrink={0} />
                  <Text fontSize="sm" noOfLines={1}>{label}</Text>
                </HStack>
                <Text fontSize="xs" color={paid ? "gray.600" : "green.600"} fontWeight="semibold" flexShrink={0}>
                  {formatServicePrice(price, type)}
                </Text>
              </HStack>
            </Tooltip>
          );
        })}
      </SimpleGrid>
    </Box>
  );
}

export default HotelFacilities;
