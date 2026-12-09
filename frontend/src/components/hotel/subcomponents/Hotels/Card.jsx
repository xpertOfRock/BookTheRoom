import { useTranslation } from "react-i18next";
import PropertyCard from "../../../ui/PropertyCard";
import ServiceIcons from "../../../ui/ServiceIcons";
import { localizeAddress } from "../../../../i18n/names";

function Card({ id, name, preview, rating, address, userScore, services = [] }) {
  const { t } = useTranslation();

  return (
    <PropertyCard
      to={`/hotels/${id}`}
      image={preview}
      title={name}
      location={localizeAddress(address)}
      userScore={userScore}
      stars={rating}
      features={<ServiceIcons types={services} label={t("hotels.facilities")} />}
      meta={t("hotels.seeRooms")}
    />
  );
}

export default Card;
