import { SimpleGrid } from "@chakra-ui/react";
import { FaBed } from "react-icons/fa";
import Room from "./subcomponents/Rooms/Room";
import EmptyState from "../ui/EmptyState";
import { PropertyCardSkeleton } from "../ui/PropertyCard";

function Rooms({ rooms, checkIn, checkOut, hotel, loading }) {
  if (loading) {
    return (
      <SimpleGrid columns={{ base: 1, md: 2 }} spacing={5}>
        {Array.from({ length: 4 }, (_, i) => (
          <PropertyCardSkeleton key={i} />
        ))}
      </SimpleGrid>
    );
  }

  if (!rooms || rooms.length === 0) {
    return (
      <EmptyState
        icon={FaBed}
        title="No free rooms for these dates"
        description="Try other dates, a wider price range or fewer categories."
      />
    );
  }

  return (
    <SimpleGrid columns={{ base: 1, md: 2 }} spacing={5}>
      {rooms.map((room) => (
        <Room
          key={`${room.hotelId}-${room.number}`}
          hotelId={room.hotelId}
          name={room.name}
          preview={room.preview}
          number={room.number}
          category={room.category}
          price={room.price}
          checkIn={checkIn}
          checkOut={checkOut}
          hotel={hotel}
        />
      ))}
    </SimpleGrid>
  );
}

export default Rooms;
