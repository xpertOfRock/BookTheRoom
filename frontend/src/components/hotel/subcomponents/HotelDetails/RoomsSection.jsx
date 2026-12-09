import { Box, Heading, Text, VStack } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import RoomsFilter from "../../../rooms/subcomponents/Rooms/RoomsFilter";
import Rooms from "../../../rooms/Rooms";

function RoomsSection({ filter, setFilter, onApplyFilters, rooms, hotelName, checkIn, checkOut, loading }) {
  const { t } = useTranslation();
  return (
    <Box w="full" bg="white" borderRadius="card" boxShadow="card" p={{ base: 4, md: 6 }}>
      <VStack spacing={6} align="stretch">
        <Box>
          <Heading size="lg">{t("rooms.available")}</Heading>
          <Text color="gray.500" mt={1}>
            {t("rooms.availableHint")}
          </Text>
        </Box>

        <RoomsFilter filter={filter} setFilter={setFilter} onApplyFilters={onApplyFilters} />

        <Rooms rooms={rooms} checkIn={checkIn} checkOut={checkOut} hotel={hotelName} loading={loading} />
      </VStack>
    </Box>
  );
}

export default RoomsSection;
