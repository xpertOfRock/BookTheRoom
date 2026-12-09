import { HStack, Icon, Text, Tooltip } from "@chakra-ui/react";
import { useTranslation } from "react-i18next";
import PropertyCard from "../../../ui/PropertyCard";
import { serviceInfo } from "../../../../constants/hotelServices";

const MAX_ICONS = 5;

function Card({ id, name, preview, rating, address, userScore, services = [] }) {
  const { t } = useTranslation();
  const shown = services.slice(0, MAX_ICONS);
  const more = services.length - shown.length;

  const features =
    services.length > 0 ? (
      <HStack spacing={2} color="gray.500" aria-label={t("hotels.facilities")}>
        {shown.map((type) => {
          const { label, icon } = serviceInfo(type);
          return (
            <Tooltip key={type} label={label} hasArrow openDelay={200}>
              <span>
                <Icon as={icon} boxSize={3.5} aria-label={label} />
              </span>
            </Tooltip>
          );
        })}
        {more > 0 && <Text fontSize="xs">+{more}</Text>}
      </HStack>
    ) : null;

  return (
    <PropertyCard
      to={`/hotels/${id}`}
      image={preview}
      title={name}
      location={address}
      userScore={userScore}
      stars={rating}
      features={features}
      meta={t("hotels.seeRooms")}
    />
  );
}

export default Card;
