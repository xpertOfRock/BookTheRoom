import { useTranslation } from "react-i18next";
import PropertyCard from "../../../ui/PropertyCard";
import { roomCategoryName } from "../../../../i18n/names";

function Room({ hotelId, name, preview, number, category, price, checkIn, checkOut, hotel }) {
  const { t } = useTranslation();
  return (
    <PropertyCard
      to={`/hotels/${hotelId}/room/${number}`}
      state={{ checkIn, checkOut, hotel }}
      image={preview}
      title={name}
      location={t("rooms.number", { number })}
      tag={roomCategoryName(category)}
      price={price}
      meta={price === undefined || price === null ? t("rooms.checkAvailability") : undefined}
    />
  );
}

export default Room;
