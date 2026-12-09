import { useTranslation } from "react-i18next";
import PropertyCard from "../ui/PropertyCard";
import { formatDate } from "../../i18n/names";

function ApartmentCard({ id, name, preview, address, userScore, createdAt, price }) {
  // Old records have the default DateTime (0001-01-01): don't show "Listed Jan 1, 1".
  const { t } = useTranslation();
  const date = createdAt ? new Date(createdAt) : null;
  const listedOn =
    date && date.getFullYear() > 2000
      ? t("apartments.listed", { date: formatDate(date) })
      : undefined;

  return (
    <PropertyCard
      to={`/apartments/${id}`}
      image={preview}
      title={name}
      location={address}
      userScore={userScore}
      price={price}
      meta={listedOn}
    />
  );
}

export default ApartmentCard;
