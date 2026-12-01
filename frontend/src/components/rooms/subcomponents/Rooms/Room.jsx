import PropertyCard from "../../../ui/PropertyCard";

export const ROOM_CATEGORIES = new Map([
  [1, "One bed"],
  [2, "Two beds"],
  [3, "Three beds"],
  [4, "Luxury"],
]);

function Room({ hotelId, name, preview, number, category, price, checkIn, checkOut, hotel }) {
  return (
    <PropertyCard
      to={`/hotels/${hotelId}/room/${number}`}
      state={{ checkIn, checkOut, hotel }}
      image={preview}
      title={name}
      location={`Room №${number}`}
      tag={ROOM_CATEGORIES.get(category) ?? "Standard"}
      price={price}
      meta={price === undefined || price === null ? "Check availability" : undefined}
    />
  );
}

export default Room;
